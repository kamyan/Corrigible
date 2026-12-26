using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// KOS aşama 4 (sunum · olaylar): olay tutanağının anlık görüntüsü Core'un public okuyucularını birebir yansıtır, saf okumadır;
    /// şalter kilidi, teleks satırları, devir fişinin ERZAK kutusu ve kişi durumları, pano kartının tecrit / görev yok etiketleri,
    /// eski dosya sekmelerinin kapanması ve karartmanın üretim tahmini. "Kâğıt" testleri olayı hata ayıklama kurulumuyla
    /// (<c>ShelterEvents.Pending</c>) açar: kurulum komut değildir, kayda girmez. Tutanak yüzü prefab'dan (TR ve EN, 14 tür).
    /// </summary>
    public sealed class Rev3ShelterEventSnapshotTests
    {
        const string PaperPrefab = "Assets/Corrigible/Desk/Prefabs/Siginak/ShelterEventPaper.prefab";
        static readonly string[] Personless = { "erzak_azaliyor", "karartma", "takas", "cagri", "konvoy" };

        [SetUp]
        public void Turkish() => DeskLoc.Instance.SetLanguage(DeskLang.Tr);

        [TearDown]
        public void RestoreTurkish() => DeskLoc.Instance.SetLanguage(DeskLang.Tr);

        /// <summary>Olaylar açık kartlı oyun; kapıya kimse gelmez, alarm artmaz.</summary>
        static Simulation Ready(uint seed = 79) => Simulation.NewGame(seed, new Balance
        {
            shelterEventsEnabled = true, planningBoardEnabled = true, liberationAlarmPerShift = 0, admissionKnockMin = 100, admissionKnockMax = 100,
        });

        static ResidentState[] Alive(Simulation sim) => sim.Board.People.Where(p => p.Alive).ToArray();

        /// <summary>Hata ayıklama kurulumu: türün açık olayı (canlı kişiler; kavgada iki kişi; izde alan; sabotajda kaynak).</summary>
        static ShelterEventInstance Open(Simulation sim, string kind)
        {
            var alive = Alive(sim);
            var e = new ShelterEventInstance { Kind = kind, OpenedShift = sim.S.Day, Amount = 3, Resource = "erzak", Area = "uretim" };
            if (!Personless.Contains(kind)) e.PersonId = alive[0].Id;
            if (kind == "kavga") e.OtherId = alive[1].Id;
            sim.ShelterEvents.Pending = e;
            return e;
        }

        // ---------------------------------------------------------------- anlık görüntü

        [Test]
        public void Build_NullWithoutEvent_AndForOrphanOrEnded()
        {
            var sim = Ready();
            Assert.IsNull(ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi()), "olay yok");
            var e = Open(sim, "hirsizlik");
            Assert.IsNotNull(ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi()));
            sim.Board.Person(e.PersonId).Alive = false;
            Assert.IsNull(ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi()), "hedefi giden (yetim) olay kâğıda çıkmaz");
            Assert.IsNull(ShelterEventSnapshotBuilder.PrintIssue(sim), "yetim olay fişi kilitlemez (Core PrintShift kapatıp geçer)");
            Open(sim, "anma").PersonId = e.PersonId;
            Assert.IsNotNull(ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi()), "anmanın hedefi ölüdür");
        }

        [Test]
        public void Build_Rows_MirrorCoreOptions_ForAllFourteenKinds([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = Ready();
            foreach (string kind in ShelterEventData.Kinds)
            {
                var e = Open(sim, kind);
                var d = ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi());
                var options = sim.ShelterEventOptions();
                Assert.IsNotNull(d, kind);
                Assert.AreEqual(ShelterEventData.Title(kind), d.Title, kind);
                Assert.AreEqual(sim.ShelterEventBody(e), d.Body, kind);
                Assert.AreEqual(Loc.F("V.{0:000} · belge çekmecesi", sim.S.Day + 1), d.Shift, "Ek 4 · E3 9d: künyenin sağı");
                Assert.AreEqual(Personless.Contains(kind), d.Person == null, kind + ": kişi satırı");
                Assert.AreEqual(options.Count, d.Rows.Count, kind);
                for (int i = 0; i < options.Count; i++)
                {
                    var o = options[i];
                    var r = d.Rows[i];
                    Assert.AreEqual(o.Id, r.Id);
                    Assert.AreEqual(Loc.F("{0} · {1}", i + 1, o.Name), r.Name);
                    // KOS aşama 6: ifşayı değiştiren karara şerit önizlemesi alt satırda eklenir
                    string preview = ShelterEventSnapshotBuilder.ExposurePreview(sim, o.Id);
                    Assert.AreEqual(preview == null ? o.Cost : Loc.F("{0}\n{1}", o.Cost, preview), r.Cost, kind + "/" + o.Id);
                    Assert.AreEqual(string.IsNullOrEmpty(o.Risk) ? null : Loc.F("Risk: {0}", o.Risk), r.Risk);
                    Assert.AreEqual(string.IsNullOrEmpty(o.KitLock) ? null : o.KitLock, r.KitLock);
                    Assert.AreEqual(o.Safe, r.Safe);
                    Assert.AreEqual(o.Safe ? Loc.T("GÜVENLİ") : null, r.SafeTag);
                    Assert.AreEqual(o.Open, r.Enabled, kind + "/" + o.Id);
                    Assert.AreEqual(o.Open ? null : Loc.F("KAPALI · {0}", o.ClosedReason), r.Closed);
                    // Rev6 S30: RİSK tonu ve KAPALI izinin rengi Core'un salt okunur bayraklarından
                    var tone = string.IsNullOrEmpty(o.Risk) ? ShelterRiskTone.Neutral : o.RiskAi ? ShelterRiskTone.Ai : ShelterRiskTone.Warn;
                    Assert.AreEqual(tone, r.RiskTone, kind + "/" + o.Id + ": RİSK tonu");
                    Assert.AreEqual(!o.Open && o.ClosedAi, r.ClosedAi, kind + "/" + o.Id + ": YZ nedenli kapalılık");
                    Assert.IsFalse(r.Selected);
                }
                Assert.IsFalse(d.ConfirmReady);
            }
        }

        [Test]
        public void Build_IsPure_AndSelectionIsPresentationOnly()
        {
            var sim = Ready();
            Open(sim, "iz");
            uint rng = sim.S.Rng.State;
            int commands = sim.Record.commands.Count;
            string board = JsonUtility.ToJson(sim.Board);
            var ui = new ShelterEventUi();
            var d = ShelterEventSnapshotBuilder.Build(sim, ui);
            ui.Align(d.Key);
            ui.SelectedId = "yoksay";
            var selected = ShelterEventSnapshotBuilder.Build(sim, ui);
            ShelterEventSnapshotBuilder.StatusLine(sim);
            ShelterEventSnapshotBuilder.PrintIssue(sim);
            ShelterEventSnapshotBuilder.TelexLines(sim, 0, out _);
            Assert.AreEqual(rng, sim.S.Rng.State, "okuyucu RNG çekmez");
            Assert.AreEqual(commands, sim.Record.commands.Count, "okuyucu komut yazmaz");
            Assert.AreEqual(board, JsonUtility.ToJson(sim.Board), "okuyucu panoyu değiştirmez");
            Assert.IsTrue(selected.ConfirmReady);
            Assert.AreEqual("yoksay", selected.Selected.Id);
            Assert.AreEqual(Loc.F("{0} · damgala", ShelterEventData.OptionName("iz", "yoksay")), selected.Confirm);
            ui.Align("başka kâğıt");
            Assert.IsFalse(ShelterEventSnapshotBuilder.Build(sim, ui).ConfirmReady, "seçim yalnız aynı kâğıtta geçerli");
        }

        [Test]
        public void ClosedOption_DisabledWithReason_AndGeneralLockDisablesAll()
        {
            var sim = Ready();
            sim.S.Alarm = sim.B.liberationAlarmThreshold - 1;
            Open(sim, "konvoy");
            var d = ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi());
            Assert.IsFalse(d.Rows[0].Enabled, "kabul: alarm eşiğe çok yakın");
            Assert.IsTrue(d.Rows[0].ClosedAi, "Rev6 S30: alarm nedenli kapalılık YZ'dir (KAPALI izi kırmızı)");
            Assert.IsFalse(d.Rows[1].ClosedAi, "açık satır");
            Assert.AreEqual(Loc.T("KAPALI"), d.Rows[0].ClosedStamp);
            StringAssert.StartsWith(Loc.F("KAPALI · {0}", ""), d.Rows[0].Closed);
            Assert.IsTrue(d.Rows[1].Enabled && d.Rows[1].Safe, "güvenli seçenek açık");
            // KARAR kutusunun ipucu yalnız açık satırları sayar (1. satır kapalı)
            Assert.AreEqual(Loc.F("önce bir satır seç ({0})", "2"), d.Confirm);

            var held = ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi(), storyHold: true);
            Assert.IsTrue(held.Rows.All(r => !r.Enabled), "açılış belgesi açıkken hiçbir satır seçilmez");
            Assert.AreEqual(Loc.T("Önce açılış belgesini kapat."), held.Note);
            Assert.AreEqual(Loc.T("karar verilemez"), held.Confirm, "açık satır yoksa ipucu numara saymaz");

            sim.S.Alarm = 0;
            Assert.AreEqual(Loc.F("önce bir satır seç ({0})", "1, 2"), ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi()).Confirm, "hepsi açık");
        }

        [Test]
        public void Decision_IsOneCommand_AndUnlocksThePrint()
        {
            var sim = Ready();
            Open(sim, "erzak_azaliyor");
            // Core gerekçesi ve tutanağın yeri: kapıdan gelir, okunup bırakılınca tepsiye iner (kayıttan devamda OLAY teleksi yeniden basılmaz)
            string issue = Loc.F("{0} Tutanak kapının çekmecesinde.", sim.ShelterEventPrintCheck());
            Assert.AreEqual(issue, ShelterEventSnapshotBuilder.PrintIssue(sim));
            var (plate, line) = SiginakShiftClose.LockReason(false, false, false, false, false, null, ShelterEventSnapshotBuilder.PrintIssue(sim));
            Assert.AreEqual(Loc.T("olay bekliyor"), plate);
            Assert.AreEqual(issue, line);
            int before = sim.Record.commands.Count;
            Assert.IsTrue(sim.DecideShelterEvent("tam").Ok);
            Assert.AreEqual(before + 1, sim.Record.commands.Count);
            Assert.IsNull(ShelterEventSnapshotBuilder.PrintIssue(sim));
            var lines = ShelterEventSnapshotBuilder.TelexLines(sim, 0, out int next);
            Assert.AreEqual(sim.ShelterEvents.Log.Count, next);
            Assert.AreEqual(Loc.T("KARAR"), lines.Single().Status);
            Assert.AreEqual(Loc.F("{0}: {1}", ShelterEventData.Title("erzak_azaliyor"), ShelterEventData.OptionName("erzak_azaliyor", "tam")), lines.Single().Message);
        }

        [Test]
        public void LockReason_EventIssue_ComesAfterThePlan()
        {
            Assert.AreEqual(Loc.T("plan düzeltilmeli"), SiginakShiftClose.LockReason(false, false, false, false, false, "plan", "olay").plate);
            Assert.AreEqual(Loc.T("olay bekliyor"), SiginakShiftClose.LockReason(false, false, false, false, false, null, "olay").plate);
            Assert.IsNull(SiginakShiftClose.LockReason(false, false, false, false, true, null, "olay").plate, "basılıyken kilit yok");
            Assert.IsNull(SiginakShiftClose.LockReason(false, false, false, false, false, null).plate);
        }

        [Test]
        public void TelexLines_EachLogKind_IfsaSkipped([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = Ready();
            string id = Alive(sim)[0].Id, name = Alive(sim)[0].Name;
            var log = sim.ShelterEvents.Log;
            void Add(string kind, string option = null, string person = null) =>
                log.Add(new ShelterEventLogEntry { Shift = sim.S.Day, Kind = kind, Option = option, PersonId = person });
            Add("bulgu", null, id); Add("bulgu_yok", null, id); Add("sokuldu", null, id); Add("ayrilma", null, id);
            Add("kapandi", "hirsizlik", id); Add("vadeli", "yatis_uzar", id); Add("vadeli", "kavga_yara", id); Add("vadeli", "yas", id);
            Add("vadeli", "cagri_guven"); Add("ifsa"); Add("iz", "tecrit", id);
            var lines = ShelterEventSnapshotBuilder.TelexLines(sim, 0, out int next);
            Assert.AreEqual(log.Count, next);
            Assert.AreEqual(10, lines.Count, "ifşa (aşama 6) atlanır");
            CollectionAssert.AreEqual(new[] { "TECRİT", "TECRİT", "TECRİT", "ERZAK", "OLAY", "OLAY", "OLAY", "OLAY", "OLAY", "KARAR" }.Select(Loc.T).ToArray(),
                lines.Select(l => l.Status).ToArray());
            Assert.AreEqual(Loc.F("{0}: tecrit bitti, bulgu yok. Görev alabilir.", name), lines[1].Message);
            Assert.AreEqual(Loc.F("{0} tutanağı kapandı: {1} artık sığınakta değil.", ShelterEventData.Title("hirsizlik"), name), lines[4].Message);
            Assert.AreEqual(Loc.T("Özgür bölge yardımsız kaldı: güven −1."), lines[8].Message);
            Assert.IsEmpty(ShelterEventSnapshotBuilder.TelexLines(sim, next, out _), "okunan satır yeniden gelmez");
        }

        // ---------------------------------------------------------------- göstergeler

        [Test]
        public void StatusTags_HungerHalfRationBlackout_OnlyWithEvents()
        {
            var sim = Ready();
            Assert.IsNull(ShelterEventSnapshotBuilder.StatusLine(sim));
            sim.Shelter.HungryStreak = 2;
            sim.Shelter.HalfRationUntil = sim.S.Day + 3;
            sim.Shelter.BlackoutShift = sim.S.Day + 1;
            Assert.AreEqual(Loc.F("{0} · {1}", Loc.F("{0} · {1}", Loc.F("AÇ {0}", 2), Loc.F("YARIM TAYIN {0} V", 3)), Loc.T("KARARTMA")),
                ShelterEventSnapshotBuilder.StatusLine(sim));
            Assert.AreEqual(Loc.F("AÇ {0}", 2), ShelterEventSnapshotBuilder.CounterTag(sim, out bool alarm));
            Assert.IsTrue(alarm);
            StringAssert.StartsWith(Loc.T("KARARTMA · üretim ve mutfak durdu"), ShelterEventSnapshotBuilder.CrtHint(sim));
            StringAssert.Contains(ShelterEventSnapshotBuilder.StatusLine(sim), PlanningBoardSnapshotBuilder.Build(sim, null, false, false, false).Header);
            Assert.AreEqual(ProductionStop.Blackout, ProductionForecast.StopOf(sim, ProductionForecast.Producer(sim.Board)), "karartmada üretim durur");

            sim.B.shelterEventsEnabled = false;
            Assert.IsNull(ShelterEventSnapshotBuilder.StatusLine(sim), "olaylar kapalıyken gösterge yok");
            Assert.IsNull(ShelterEventSnapshotBuilder.CounterTag(sim, out _));
        }

        [Test]
        public void SlipAndBoard_IsolatedIdleAndRations()
        {
            var sim = Ready();
            var alive = Alive(sim);
            var iso = alive[0];
            iso.Isolated = true;
            iso.Job = "rest";
            sim.Admission.File(iso.Id).IsolatedUntil = sim.S.Day + 3;
            var idle = alive[1];
            idle.Job = "rest";
            sim.Admission.File(idle.Id).IdleUntil = sim.S.Day + 1;
            sim.Shelter.HungryStreak = 1;

            var facts = HandoverSlipFactsBuilder.Build(sim);
            var isoRow = facts.shelter.Single(r => r.name == iso.Name);
            Assert.AreEqual(SlipPersonState.Isolated, isoRow.state);
            Assert.AreEqual(3, isoRow.stateShifts);
            Assert.AreEqual(Loc.F("tecritte {0}", 3), HandoverSlipFormat.StateWord(isoRow.state, isoRow.stateShifts));
            var idleRow = facts.shelter.Single(r => r.name == idle.Name);
            Assert.AreEqual(SlipPersonState.Idle, idleRow.state);
            Assert.AreEqual(1, idleRow.stateShifts);
            // DOSYA kutuları eski kabul yoluyla kalktı (aşama 7): iki iz de olsa fişte DOSYA kutusu yok
            var clued = sim.Admission.File(alive[2].Id);
            clued.ClueCount = 2;
            facts = HandoverSlipFactsBuilder.Build(sim);
            Assert.IsTrue(facts.warnings.All(w => System.Enum.IsDefined(typeof(SlipWarningKind), w.kind)), "DOSYA kutusu yok (türleri de söküldü)");
            clued.ClueCount = 0;
            var box = HandoverSlipFormat.Format(facts).Warnings.Single(w => w.Kind == SlipWarningKind.Rations);
            Assert.AreEqual(Loc.T("ERZAK ·"), box.Prefix);
            StringAssert.StartsWith(Loc.F("aç {0} V", 1), box.Text);

            var s = PlanningBoardSnapshotBuilder.Build(sim, new BoardUiState { SelectedId = iso.Id }, false, false, false);
            var card = s.Person(iso.Id);
            Assert.IsTrue(card.Isolated);
            Assert.AreEqual(Loc.F("Tecritte · {0} v.", 3), card.Strip);
            Assert.AreEqual(Loc.F("Görev yok · {0} v.", 1), s.Person(idle.Id).Strip);
            CollectionAssert.IsSubsetOf(new[] { iso.Id, idle.Id }, s.DeckOrder.Skip(s.DeckOrder.Count - 2).ToArray(), "tecritte ve görevsiz destenin altında");
            Assert.IsTrue((CardStateOverlay.StatesOf(card) & PersonStates.Isolated) != 0);
            Assert.AreEqual(Loc.F("TECRİT · {0} V", 3), s.Folder.TagText);
            // Eski kabul satırları (ERİŞİM · TAM ERİŞİM, İNCELEME · yok) olay modelinde yazılmaz; kısıtlı kişide "Erişim: KISITLI" kalır
            // (Ek 4 · E4 adım 8, S85: DossierRight tasarımın düzeninde etiketsiz cümle satırı)
            var labels = s.Folder.Right.Concat(s.Folder.DossierRight).Select(l => l.Label).ToList();
            CollectionAssert.DoesNotContain(labels, Loc.T("İNCELEME"), "İNCELEME satırı yok");
            CollectionAssert.DoesNotContain(labels, Loc.T("ERİŞİM"), "kısıtsız kişide ERİŞİM satırı yok");
            Assert.IsFalse(s.Folder.DossierRight.Any(l => l.Value == Loc.T("Erişim: KISITLI")), "kısıtsız kişide erişim satırı yok");
            alive[2].Restricted = true;
            var restricted = PlanningBoardSnapshotBuilder.Build(sim, new BoardUiState { SelectedId = alive[2].Id }, false, false, false).Folder;
            Assert.IsTrue(restricted.DossierRight.Any(l => l.Label == null && l.Value == Loc.T("Erişim: KISITLI") && l.Tone == StripTone.Red),
                "olay kısıtı dosyada okunur");
            sim.B.shelterEventsEnabled = false;
            var legacy = PlanningBoardSnapshotBuilder.Build(sim, new BoardUiState { SelectedId = idle.Id }, false, false, false).Folder;
            Assert.IsFalse(legacy.Right.Any(l => l.Label == Loc.T("İNCELEME")), "eski satırlar olaylar kapalıyken de yok (aşama 7)");
            sim.B.shelterEventsEnabled = true;
        }

        // ---------------------------------------------------------------- gizlilik ve eşlik

        /// <summary>Olaylar açık, olağan olaylar susturulmuş; iz gecikmesi 1. <paramref name="robots"/>: her aday sızmacı; değilse insan izi.</summary>
        static Balance Chain(bool robots)
        {
            var b = new Balance
            {
                shelterEventsEnabled = true, planningBoardEnabled = true, liberationAlarmPerShift = 0, liberationAlarmPerFailure = 0,
                boardStartSupplies = 60, boardSuppliesCapacity = 100, eventGapMin = 1, eventGapMax = 1, desertStreak = 0,
                candidateEmergencyBelow = 0, candidateTier0CostChance = 0,
                traceDelayMin = 1, traceDelayMax = 1, secondTraceGapMin = 1, secondTraceGapMax = 1,
            };
            foreach (string kind in ShelterEventData.Ordinary)
            {
                var name = new System.Collections.Generic.Dictionary<string, string>
                {
                    { "buyuk_hirsizlik", "BigTheft" }, { "kacak", "Deserter" }, { "erzak_azaliyor", "LowRation" }, { "hirsizlik", "Theft" },
                    { "agir_yarali", "Wounded" }, { "kavga", "Feud" }, { "anma", "Memorial" }, { "karartma", "Blackout" },
                    { "takas", "Trade" }, { "cagri", "Call" }, { "konvoy", "Convoy" },
                }[kind];
                typeof(Balance).GetField("event" + name + "Max").SetValue(b, 0);
            }
            double robot = robots ? 1 : 0;
            b.candidateTier0Robot = b.candidateTier1Robot = b.candidateTier2Robot = robot;
            b.humanTraceChance = robots ? 0 : 1;
            b.humanSecondTraceChance = 0;
            return b;
        }

        static void Close(Simulation sim)
        {
            Assert.IsTrue(sim.PrintShift().Ok);
            Assert.IsTrue(sim.FileShift(sim.Board.ReceiptId).Ok);
        }

        /// <summary>İlk grup geri çevrilir, ikincinin ilk adayı alınır, iz kâğıdı açılana dek kapanış (yalnız komut).</summary>
        static string ToIz(Simulation sim)
        {
            for (int g = 0; sim.Admission.Group.Count == 0 && g < 10; g++) Close(sim);
            Assert.IsTrue(sim.PassCandidates().Ok);
            for (int g = 0; sim.Admission.Group.Count == 0 && g < 10; g++) Close(sim);
            string id = sim.Admission.Group[0].Resident.Id;
            Assert.IsTrue(sim.ChooseCandidate(id).Ok);
            for (int g = 0; sim.PendingShelterEvent == null && g < 8; g++) Close(sim);
            Assert.AreEqual("iz", sim.PendingShelterEvent?.Kind, "iz kâğıdı açılmadı (gün " + sim.S.Day + ")");
            return id;
        }

        static string Paper(ShelterEventPaperData d) => string.Join("\n", new[] { d.Key, d.Kind, d.Shift, d.Title, d.Person, d.Body, d.Confirm, d.Note, d.HoverLine }
            .Concat(d.Rows.SelectMany(r => new[] { r.Id, r.Name, r.SafeTag, r.Cost, r.Risk, r.KitLock, r.Closed, r.ClosedStamp, r.Enabled.ToString(), r.Safe.ToString() })));

        /// <summary>
        /// Gizlilik (tasarım §7): aynı tohum ve aynı komutlarla sızmacının ve iz bırakan insanın iz kâğıdı, kart şeridi, dosya etiketi ve
        /// tecrit kararından sonraki şerit ve fiş satırı birebir aynıdır (sunum gizli kimliği okumaz).
        /// </summary>
        [Test]
        public void Privacy_IzPaper_SameForHumanAndInfiltrator([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var robot = Simulation.NewGame(79, Chain(true));
            var human = Simulation.NewGame(79, Chain(false));
            string a = ToIz(robot), b = ToIz(human);
            Assert.AreEqual(a, b, "aynı aday");
            Assert.AreEqual(robot.S.Day, human.S.Day, "iz aynı kapanışta");
            Assert.AreEqual(Paper(ShelterEventSnapshotBuilder.Build(robot, new ShelterEventUi())), Paper(ShelterEventSnapshotBuilder.Build(human, new ShelterEventUi())), "iz kâğıdı");
            System.Func<Simulation, string> board = sim =>
            {
                var s = PlanningBoardSnapshotBuilder.Build(sim, new BoardUiState { SelectedId = a }, false, false, false);
                var c = s.Person(a);
                return c.Strip + "|" + c.Isolated + "|" + s.Folder.TagText + "|" + s.Header + "|" + string.Join(",", s.DeckOrder);
            };
            Assert.AreEqual(board(robot), board(human), "kart ve dosya (iz)");
            Assert.AreEqual(Loc.F("İZ {0}", 1), PlanningBoardSnapshotBuilder.Build(robot, new BoardUiState { SelectedId = a }, false, false, false).Folder.TagText);

            Assert.IsTrue(robot.DecideShelterEvent("tecrit").Ok);
            Assert.IsTrue(human.DecideShelterEvent("tecrit").Ok);
            Assert.AreEqual(board(robot), board(human), "kart ve dosya (tecrit)");
            Assert.AreEqual(string.Join("/", ShelterEventSnapshotBuilder.TelexLines(robot, 0, out _).Select(t => t.Status + t.Message)),
                string.Join("/", ShelterEventSnapshotBuilder.TelexLines(human, 0, out _).Select(t => t.Status + t.Message)), "teleks satırları");
            var rf = HandoverSlipFactsBuilder.Build(robot).shelter.Single(r => r.name == robot.Board.Person(a).Name);
            var hf = HandoverSlipFactsBuilder.Build(human).shelter.Single(r => r.name == human.Board.Person(a).Name);
            Assert.AreEqual(rf.state + "/" + rf.stateShifts, hf.state + "/" + hf.stateShifts, "fiş satırı");
            Assert.AreEqual(SlipPersonState.Isolated, rf.state);
        }

        /// <summary>Pano bırakış kuralı Core'un görev denetimiyle aynı: tecrit, görev yok, olay kısıtı (yalnız Eğitim ve Boşta).</summary>
        [Test]
        public void DropRules_JobCheck_MatchesCore_ForIsolatedIdleAndRestricted()
        {
            var sim = Ready();
            var alive = Alive(sim);
            var iso = alive[0];
            iso.Isolated = true;
            sim.Admission.File(iso.Id).IsolatedUntil = sim.S.Day + 3;
            var idle = alive[1];
            sim.Admission.File(idle.Id).IdleUntil = sim.S.Day + 1;
            var res = alive[2];
            res.Restricted = true;
            sim.Admission.File(res.Id).RestrictedUntil = sim.S.Day + 3;
            foreach (var p in new[] { iso, idle, res })
            {
                p.Job = "rest";
                foreach (string job in new[] { "tek", "emp", "ana", "craft", "cook" })
                {
                    string core = sim.AssignResidentCheck(p.Id, job);
                    Assert.IsNotNull(core, p.Name + " → " + job + ": Core reddeder");
                    Assert.IsFalse(BoardDropRules.Valid(BoardCardKind.Person, p.Id, BoardTarget.Pocket(job), sim), p.Name + " → " + job + ": pano da reddeder");
                    Assert.AreEqual(core, BoardDropRules.Reason(BoardCardKind.Person, p.Id, BoardTarget.Pocket(job), sim), p.Name + " → " + job + ": aynı gerekçe");
                }
            }
        }

        // ---------------------------------------------------------------- dinlenme metni ve enum sırası

        /// <summary>ERZAK sayacının fark fişi: dinlenme metni varken görünür; geçici fiş kalkınca ona döner; null kaldırır.</summary>
        [Test]
        public void DeltaSlip_RestText_ReturnsAfterTransient_AndClears()
        {
            var go = new GameObject("DeltaSlip test");
            try
            {
                var text = new GameObject("Yazı").AddComponent<TMPro.TextMeshPro>();
                text.transform.SetParent(go.transform, false);
                var slip = go.AddComponent<DeltaSlip>();
                slip.Configure(null, text);
                go.SetActive(false);
                slip.SetRest("AÇ 2", Color.red);
                Assert.IsTrue(slip.Visible && slip.ShowingRest);
                Assert.AreEqual("AÇ 2", slip.Text);
                slip.Show("+3", Color.green);
                Assert.IsFalse(slip.ShowingRest, "geçici fiş üstte");
                Assert.AreEqual("+3", slip.Text);
                slip.SetRest("YARIM TAYIN 3 V", Color.black);
                Assert.AreEqual("+3", slip.Text, "geçici fiş sürerken dinlenme metni beklemede");
                slip.Hide();
                Assert.IsTrue(slip.ShowingRest, "geçici fiş kalkınca dinlenme metni");
                Assert.AreEqual("YARIM TAYIN 3 V", slip.Text);
                slip.Show("−1", Color.red, pin: true);
                slip.Release();
                slip.Hide();
                Assert.AreEqual("YARIM TAYIN 3 V", slip.Text, "iğne kalkınca da dinlenme metni");
                slip.SetRest(null, Color.black);
                Assert.IsFalse(slip.Visible, "null dinlenme metni fişi kaldırır");
                Assert.IsNull(slip.RestText);
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Yan dosyada sayıyla saklanan enumlara yalnız sona eklendi (eski fişler bozulmaz).</summary>
        [Test]
        public void Enums_OnlyAppended()
        {
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5, 6 }, new[] { SlipPersonState.None, SlipPersonState.Hurt, SlipPersonState.Down, SlipPersonState.Restricted,
                SlipPersonState.RestrictionEnded, SlipPersonState.Isolated, SlipPersonState.Idle }.Select(x => (int)x).ToArray());
            // Aşama 7: eski kabulün uyarıları (0–3) söküldü; kalanların sayısı korunur
            CollectionAssert.AreEqual(new[] { 4, 5, 6, 7 }, new[] { SlipWarningKind.DoorLastShift, SlipWarningKind.Rations, SlipWarningKind.Exposure,
                SlipWarningKind.ShelterShort }.Select(x => (int)x).ToArray());
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, new[] { ProductionStop.None, ProductionStop.NoMaker, ProductionStop.Starvation, ProductionStop.StoreFull,
                ProductionStop.Blackout }.Select(x => (int)x).ToArray());
        }

        // ---------------------------------------------------------------- yüz

        static void Rgb(string hex, Color actual, string what)
        {
            Assert.IsTrue(ColorUtility.TryParseHtmlString(hex, out var e), hex);
            Assert.AreEqual(e.r, actual.r, 0.01f, what + " (r)");
            Assert.AreEqual(e.g, actual.g, 0.01f, what + " (g)");
            Assert.AreEqual(e.b, actual.b, 0.01f, what + " (b)");
        }

        /// <summary>
        /// Rev6 S30 (3.18): olağan KAPALI izi gri kesik (#675F50), nedeni YZ ise kırmızı (#9A1E14); kapalı satırda bedel yazılmaz, iz BEDEL
        /// sütununda, gerekçe RİSK sütununda. RİSK amber (#8A4A12), YZ'ye dokunuyorsa kırmızı; EŞİK kırmızı kalır (ayrı anahtar). Seçili
        /// satırın bandı yalnız o satırda; satır seçiliyken KARAR düğmesi koyu (#2B2722), yazısı kâğıt rengi (#EEE6D0).
        /// </summary>
        [Test]
        public void Face_Colours_S30()
        {
            var root = PrefabUtility.LoadPrefabContents(PaperPrefab);
            try
            {
                var face = root.GetComponent<ShelterEventPaperFace>();
                float costX = ShelterEventPaperFace.CostColumnX, riskX = ShelterEventPaperFace.RiskColumnX;

                // Konvoy: alarm eşiğe yakın → "kabul" kapalı, nedeni YZ
                var sim = Ready();
                sim.S.Alarm = sim.B.liberationAlarmThreshold - 1;
                Open(sim, "konvoy");
                var d = ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi());
                Assert.IsTrue(d.Rows[0].ClosedAi, "kurulum: YZ nedenli kapalı satır");
                face.Bind(d);
                Assert.IsFalse(face.Overflowing);
                var dashed = face.RowStampDashed(0);
                Assert.IsNotNull(dashed, "KAPALI izinin kesik çerçevesi bağlı");
                Assert.IsTrue(dashed.gameObject.activeInHierarchy, "kesik çerçeve görünür");
                Rgb("#9A1E14", dashed.color, "YZ nedenli KAPALI izi kırmızı");
                Rgb("#9A1E14", face.RowStampText(0).color, "YZ nedenli KAPALI yazısı kırmızı");
                Rgb("#9A1E14", face.RowClosed(0).color, "YZ nedenli gerekçe kırmızı");
                Assert.IsFalse(face.RowCost(0).gameObject.activeSelf, "kapalı satırda bedel yazılmaz");
                float stampX = face.RowStamp(0).anchoredPosition.x;
                Assert.IsTrue(stampX > costX && stampX < riskX, "KAPALI izi BEDEL sütununda (" + stampX + " mm)");
                Assert.AreEqual(riskX, face.RowClosed(0).rectTransform.anchoredPosition.x, 0.01f, "gerekçe RİSK sütununda");
                Assert.IsTrue(face.RowCost(1).gameObject.activeSelf, "açık satırın bedeli yazılı");
                Assert.AreEqual(costX, face.RowCost(1).rectTransform.anchoredPosition.x, 0.01f, "bedel BEDEL sütununda");

                d.Rows[0].ClosedAi = false;
                face.Bind(d);
                Rgb("#675F50", face.RowStampDashed(0).color, "olağan KAPALI izi gri");
                Rgb("#675F50", face.RowClosed(0).color, "olağan gerekçe gri");

                // İz: tecrit (amber risk), yolla (risk yok), yoksay (YZ riski, güvenli)
                sim = Ready();
                Open(sim, "iz");
                d = ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi());
                Assert.IsTrue(d.Rows[0].Enabled, "kurulum: tecrit açık");
                Assert.AreEqual(ShelterRiskTone.Warn, d.Rows[0].RiskTone, "kurulum: tecrit riski amber");
                Assert.AreEqual(ShelterRiskTone.Ai, d.Rows[2].RiskTone, "kurulum: yoksay riski YZ");
                d.Rows[2].SafeWarn = true;
                d.Rows[0].Selected = true;
                d.ConfirmReady = true;
                face.Bind(d);
                Assert.IsFalse(face.Overflowing);
                Rgb("#8A4A12", face.RowRisk(0).color, "RİSK amber");
                Rgb("#9A1E14", face.RowRisk(2).color, "YZ riski kırmızı");
                Assert.AreEqual(riskX, face.RowRisk(0).rectTransform.anchoredPosition.x, 0.01f, "risk RİSK sütununda");
                Rgb("#9A1E14", face.RowSafe(2).color, "EŞİK kırmızı (shelterEvent.ink.safeWarn)");
                Assert.IsTrue(face.RowBand(0).gameObject.activeSelf, "seçili satırın bandı");
                Assert.IsFalse(face.RowBand(1).gameObject.activeSelf, "seçili olmayan satırda bant yok");
                Assert.IsFalse(face.RowBand(2).gameObject.activeSelf);
                // Ek 4 · E3 9d: opak bant #F0E3AC, siyah düğme #1E1B16 ve yazısı #FFF8E9 (tokenlardan)
                Rgb("#F0E3AC", face.RowBand(0).color, "bant opak sarı");
                Assert.AreEqual(1f, face.RowBand(0).color.a, 1e-4f, "bant opak");
                Assert.IsTrue(face.ConfirmFill.gameObject.activeSelf, "KARAR düğmesi");
                Rgb("#1E1B16", face.ConfirmFill.color, "satır seçiliyken siyah düğme");
                Rgb("#FFF8E9", face.ConfirmButton.color, "düğmenin yazısı açık krem");
                Assert.IsTrue(face.ConfirmButton.gameObject.activeSelf, "KARARI DAMGALA yazısı");
                Assert.AreEqual(d.Rows[0].Name, face.ConfirmText.text, "KARAR kutusunda seçili satırın adı");
                Assert.IsTrue(face.RowCross(0).gameObject.activeSelf, "seçili satırın kutusunda ×");
                Assert.IsFalse(face.RowCross(1).gameObject.activeSelf, "seçilmeyen satırda × yok");

                d.Rows[0].Selected = false;
                d.ConfirmReady = false;
                face.Bind(d);
                Assert.IsFalse(face.RowBand(0).gameObject.activeSelf, "seçim kalkınca bant söner");
                Assert.IsFalse(face.ConfirmFill.gameObject.activeSelf, "seçimsiz düğme gizli (SORU K8R-14 varsayılanı)");
                Assert.IsFalse(face.ConfirmButton.gameObject.activeSelf, "seçimsiz düğme yazısı gizli");
                Assert.AreEqual(d.Confirm, face.ConfirmText.text, "seçim yokken ipucu");
                Assert.IsFalse(face.RowCross(0).gameObject.activeSelf, "seçim kalkınca × söner");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>
        /// Rev6 3.18: puntolar K8D pikselinden türer (<see cref="ShelterEventPaperFace.PxPerMm"/>): gövde, bedel ve risk ≥ 20 px (yarım piksel
        /// pay), satır adı ≥ 22 px, künye, sütun başlıkları ve KAPALI izi ≥ 14 px.
        /// </summary>
        [Test]
        public void Face_K8D_PixelSizes()
        {
            var root = PrefabUtility.LoadPrefabContents(PaperPrefab);
            try
            {
                var face = root.GetComponent<ShelterEventPaperFace>();
                float px = ShelterEventPaperFace.PxPerMm;
                Assert.Greater(px, 4f, "K8D mm başına piksel (0,62 · 1080 / 148 ≈ 4,52)");
                var sim = Ready();
                sim.S.Alarm = sim.B.liberationAlarmThreshold - 1;
                Open(sim, "konvoy");
                var d = ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi());
                face.Bind(d);
                Assert.IsFalse(face.Overflowing);
                float value = ShelterEventPaperFace.ValuePx - 0.5f;
                // Ek 4 · E3 9d: kapalı gerekçesi LF 500 17, risk LF 600 18 (shelterEvent.layout.row.*)
                float reason = SiginakTheme.Active.NumberOf("shelterEvent.layout.row.closedReasonPx", -1) - 0.5f;
                Assert.GreaterOrEqual(reason, 16.5f, "kapalı gerekçesinin tokenı");
                Assert.GreaterOrEqual(face.Body.fontSize * px, 19.5f, "gövde");
                Assert.GreaterOrEqual(face.RowCost(1).fontSize * px, value, "bedel");
                Assert.GreaterOrEqual(face.RowClosed(0).fontSize * px, reason, "kapalı gerekçesi");
                Assert.GreaterOrEqual(face.RowName(0).fontSize * px, 21.5f, "satır adı");
                Assert.GreaterOrEqual(face.RowStampText(0).fontSize * px, 13.5f, "KAPALI izi");
                foreach (var t in new[] { face.Header, face.ColDecision, face.ColCost, face.ColRisk })
                    Assert.GreaterOrEqual(t.fontSize * px, 13.5f, t.name);

                sim = Ready();
                Open(sim, "iz");
                face.Bind(ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi()));
                Assert.IsTrue(face.RowRisk(0).gameObject.activeSelf, "kurulum: tecritin riski yazılı");
                Assert.GreaterOrEqual(face.RowRisk(0).fontSize * px, ShelterEventPaperFace.RiskPx - 0.5f, "risk");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>
        /// Ek 4 · E3 9d (K50, cevap Q8: tasarım K8R): ER2'nin durumu (konvoy, kabul açık ve seçili): fontlar ve puntolar tokenın ya da tasarımın
        /// (kaynak testi; plan §0.3): künyenin iki yanı CP 700 15 (aralık 1 px, <c>layout.head.px</c>/<c>shiftPx</c>; tasarımın elle ölçümü,
        /// adım 9 SORU 2: planın sol 14 / 1,5 px'i değil), başlık CP 700 44, ad LF 600 22, BEDEL CP 700 20, RİSK
        /// LF 600 18, KARAR seçimi LF 600 20, düğme LF 700 18, × LF 500 17; yerler (mm): künye tabanı, çift çizgi, sütunlar 115,6 / 170,4,
        /// satır adımı ≥ 14,16 ve altında çizgi, işaret kutusu 7,2, KARAR kutusu 91 × 33,36 (alt pay 7,56), düğme 81,84 × 11,52; kıskaç
        /// ortada ve üst kenara taşar; iç çerçeve ve kırmızı çizgi yok.
        /// </summary>
        [Test]
        public void Face_E3Step9_DesignLayout()
        {
            var root = PrefabUtility.LoadPrefabContents(PaperPrefab);
            try
            {
                var face = root.GetComponent<ShelterEventPaperFace>();
                var t = SiginakTheme.Active;
                float px = ShelterEventPaperFace.PxPerMm;
                Assert.AreEqual(1000f / 240f, px, 1e-3f, "K8D 4,1667 px/mm");
                var sim = Ready();
                Open(sim, "konvoy");
                var d = ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi { ForKey = null });
                int accept = d.Rows.FindIndex(r => r.Id == "kabul");
                Assert.IsTrue(d.Rows[accept].Enabled, "kurulum: kabul açık");
                d.Rows[accept].Selected = true;
                d.ConfirmReady = true;
                face.Bind(d);
                Assert.IsFalse(face.Overflowing, "taşma yok");

                void Font(TMP_Text x, string asset, float sizePx, float spacingPx, string what)
                {
                    Assert.IsNotNull(x, what);
                    StringAssert.StartsWith(asset, x.font.name, what + " fontu");
                    Assert.AreEqual(sizePx, x.fontSize * px, 0.01f, what + " punto (px)");
                    Assert.AreEqual(spacingPx, x.characterSpacing / 100f * sizePx, 0.06f, what + " harf aralığı (px)");
                }
                // Künyenin iki yanı aynı biçimde (tasarımın elle ölçümü: CP 700 15, aralık 1 px; layout.head)
                Font(face.Header, "CP-Bold", t.NumberOf("shelterEvent.layout.head.px", -1), 1f, "künye");
                Font(face.Shift, "CP-Bold", t.NumberOf("shelterEvent.layout.head.shiftPx", -1), 1f, "künye sağı");
                Assert.AreEqual(15f, t.NumberOf("shelterEvent.layout.head.px", -1), 1e-4f);
                Assert.IsFalse(face.Compact, "ER2'nin verisi tasarımın yerleşimine sığar");
                Font(face.Title, "CP-Bold", 44, 1f, "başlık");
                Font(face.Body, "LF-Regular", 20, 0, "gövde");
                Font(face.ColDecision, "CP-Bold", 14, 2f, "SEÇENEK");
                Font(face.ColCost, "CP-Bold", 14, 2f, "BEDEL");
                Font(face.RowName(accept), "LF-SemiBold", 22, 0, "satır adı");
                Font(face.RowCost(accept), "CP-Bold", 20, 0, "BEDEL değeri");
                Font(face.ConfirmWord, "CP-Bold", 14, 2f, "KARAR");
                Font(face.ConfirmText, "LF-SemiBold", 20, 0, "KARAR seçimi");
                Font(face.ConfirmButton, "LF-Bold", 18, 1f, "KARARI DAMGALA");
                Font(face.RowCross(accept), "LF-Medium", 17, 0, "×");
                Assert.AreEqual("KARARI DAMGALA", face.ConfirmButton.GetComponent<DeskLocText>().Source, "düğme sabit yazısı");
                StringAssert.StartsWith("LF-SemiBold", face.RowRisk(0).font.name, "RİSK LF 600");
                StringAssert.StartsWith("LF-Medium", face.RowClosed(0).font.name, "kapalı gerekçe LF 500");
                StringAssert.StartsWith("LF-Regular", face.Note.font.name, "not LF 400");
                Assert.AreEqual(Loc.F("V.{0:000} · belge çekmecesi", sim.S.Day + 1), face.Shift.text, "SORU K8R-11 varsayılanı");

                // Yerler (mm; tuvalde y aşağı, PlaceLine'ın konumu −taban)
                float H = ShelterEventPaperFace.HeightMm, pad = t.NumberOf("shelterEvent.layout.padMm", -1);
                Assert.AreEqual(10f, pad, 1e-4f, "kenar payı 10 mm (42 px)");
                Assert.AreEqual(-t.NumberOf("shelterEvent.layout.head.baselineMm", -1), face.Header.rectTransform.anchoredPosition.y, 1e-3f, "künye tabanı");
                Assert.AreEqual(face.Header.rectTransform.anchoredPosition.y, face.Shift.rectTransform.anchoredPosition.y, 1e-3f, "künyenin iki yanı aynı tabanda");
                Assert.AreEqual(240f - pad, face.Shift.rectTransform.anchoredPosition.x, 1e-3f, "künye sağı sağ kenara dayalı");
                Assert.IsTrue(face.HeadRuleThick.gameObject.activeSelf && face.HeadRuleThin.gameObject.activeSelf, "çift çizgi");
                Assert.Less(face.HeadRuleThick.rectTransform.anchoredPosition.y, face.Header.rectTransform.anchoredPosition.y, "çizgi künyenin altında");
                Assert.AreEqual(115.6f, face.RowCost(accept).rectTransform.anchoredPosition.x, 1e-3f, "BEDEL x 115,6 mm (481,5 px)");
                Assert.AreEqual(170.4f, face.ColRisk.rectTransform.anchoredPosition.x, 1e-3f, "RİSK x 170,4 mm (709,8 px)");
                float rowMin = t.NumberOf("shelterEvent.layout.row.minMm", -1);
                for (int i = 0; i < d.Rows.Count; i++)
                {
                    var r = face.RowRect(i);
                    Assert.GreaterOrEqual(r.height, rowMin - 1e-3f, "satır adımı ≥ 59 px: " + i);
                    if (i > 0) Assert.AreEqual(face.RowRect(i - 1).yMax, r.yMin, 1e-3f, "satırlar art arda: " + i);
                    Assert.IsTrue(face.RowRule(i).gameObject.activeSelf, "satırın altında çizgi: " + i);
                    // Box sol üst pivotlu: anchoredPosition.y = −üst kenar; çizginin ortası satırın alt kenarı
                    Assert.AreEqual(r.yMax, -face.RowRule(i).rectTransform.anchoredPosition.y + face.RowRule(i).rectTransform.sizeDelta.y / 2f, 1e-3f, "çizgi satırın altında: " + i);
                }
                Assert.IsFalse(face.RowRule(2).gameObject.activeSelf, "üçüncü satır yok, çizgisi de");
                var mark = face.RowMark(accept);
                Assert.AreEqual(7.2f, mark.top.rectTransform.sizeDelta.x, 1e-3f, "işaret kutusu 30 px");
                Assert.AreEqual(t.NumberOf("shelterEvent.layout.row.markBorderMm", -1), mark.top.rectTransform.sizeDelta.y, 1e-4f, "kutu kenarı 2 px");
                Assert.AreEqual(pad + 7.2f + 3.3f, face.RowName(accept).rectTransform.anchoredPosition.x, 1e-3f, "ad x 85,5 px");
                var band = face.RowBand(accept).rectTransform;
                Assert.AreEqual(pad - t.NumberOf("shelterEvent.layout.row.bandOverhangMm", -1), band.anchoredPosition.x, 1e-3f, "bant içeriğin dışına taşar");
                var box = face.ConfirmRect;
                Assert.AreEqual(new Vector2(91f, 33.36f), box.size, "KARAR kutusu 379 × 139 px");
                Assert.AreEqual(240f - pad, box.xMax, 1e-3f, "kutu sağ kenarda");
                Assert.AreEqual(H - 7.56f, box.yMax, 1e-3f, "alt pay 31,5 px");
                var btn = face.ButtonRect;
                Assert.AreEqual(new Vector2(81.84f, 11.52f), btn.size, "düğme 341 × 48 px");
                Assert.AreEqual(box.xMin + 4.56f, btn.xMin, 1e-3f);
                Assert.AreEqual(box.yMin + t.NumberOf("shelterEvent.layout.confirm.buttonTopMm", -1), btn.yMin, 1e-3f, "düğmenin üstü kutunun 74,5 px altında (ölçüm)");
                Assert.IsTrue(face.ConfirmContains(btn.center) && face.ConfirmContains(new Vector2(box.xMin + 1f, box.yMin + 1f)), "tık alanı kutunun tamamı");
                Assert.IsTrue(face.ClipBody.gameObject.activeInHierarchy, "metal kıskaç");
                var clip = face.ClipBody.rectTransform;
                Assert.AreEqual(120f, clip.anchoredPosition.x + clip.sizeDelta.x * (0.5f - clip.pivot.x), 1e-3f, "kıskaç ortada");
                Assert.Less(-clip.anchoredPosition.y, 0f, "kıskaç üst kenara taşar");
                Assert.IsNull(root.transform.Find("Face/Content/Kırmızı çizgi"), "kırmızı çizgi kalktı");
                Assert.IsNull(root.transform.Find("Face/Content/İç çerçeve üst"), "iç çerçeve kalktı");

                // 9c: elde son işlem sonrası kâğıt ve örtü; tepside ışıklı Quad ve kenar
                Assert.IsFalse(face.PostWorldPaper.gameObject.activeSelf, "tepside PostWorld kâğıdı kapalı");
                face.SetPostWorld(true);
                Assert.IsTrue(face.PostWorldPaper.gameObject.activeSelf && face.PostWorldShade.gameObject.activeSelf, "elde kâğıt ve örtü");
                Assert.AreEqual(0, face.PostWorldPaper.transform.GetSiblingIndex(), "kâğıt ilk çocuk");
                Assert.AreEqual(face.PostWorldShade.transform.parent.childCount - 1, face.PostWorldShade.transform.GetSiblingIndex(), "örtü son çocuk");
                Rgb("#F0E7D4", face.PostWorldPaper.color, "ışıksız kâğıt");
                face.SetPostWorld(false);
                Assert.IsFalse(face.PostWorldPaper.gameObject.activeSelf, "elden çıkınca kapalı");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>
        /// Ek4-S112: çekmeceden alınan kâğıt ilk karede opak PostWorld'dür ve üstünde çekmece ışığının izi (doku, kâğıtla mürekkebin
        /// arasında) tam alfayla durur, crossfadeS saniyede söner; inişin geçişinde alınırsa ışıklı kâğıdın görünen payından başlar; geçişte
        /// bırakılırsa sürer; gizlenince ve EVRAK tepsisinden alışta iz yoktur.
        /// </summary>
        [Test]
        public void View_TakenFromTheDrawer_DrawerLightFades()
        {
            var root = PrefabUtility.LoadPrefabContents(PaperPrefab);
            var camGo = new GameObject("Kamera", typeof(Camera));
            var door = new GameObject("Çekmece çapası");
            try
            {
                var view = root.GetComponent<ShelterEventPaperView>();
                var face = root.GetComponent<ShelterEventPaperFace>();
                view.View = camGo.GetComponent<Camera>();
                SceneManager.MoveGameObjectToScene(door, root.scene);
                door.transform.position = new Vector3(0.4f, 0.8f, 0.3f);
                var so = new SerializedObject(view);
                so.FindProperty("doorAnchor").objectReferenceValue = door.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
                var sim = Ready();
                Open(sim, "konvoy");
                var data = ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi());
                var light = face.DrawerLight;
                Assert.IsNotNull(light, "ışık izi bağlı");
                Assert.IsNotNull(light.sprite, "ölçülmüş doku");
                Assert.IsFalse(light.raycastTarget);
                float cross = ShelterEventPaperView.CrossfadeS;
                const float dt = 1f / 60f;
                void Same(float want, string at)
                {
                    Assert.AreEqual(want, view.DrawerLight, 2e-3f, at);
                    Assert.AreEqual(want, light.color.a, 2e-3f, at + ": dokunun alfası");
                    Assert.AreEqual(want > 0f, light.gameObject.activeSelf, at + ": açıklık");
                    Assert.AreEqual(ShelterEventPaperFace.PostWorldPaperColour.a * view.Cover, face.PostWorldPaper.color.a, 1e-4f, at + ": kâğıdın alfası");
                }
                void Run() { for (int i = 0; i < 60 && view.Moving; i++) view.Advance(dt); }

                view.Bind(data, false, true);
                Assert.AreEqual(ShelterEventPaperView.Where.Door, view.State);
                Assert.IsTrue(view.ToHand());
                Assert.IsTrue(view.Toning && view.PostWorld);
                Assert.AreEqual(1f, view.Cover, 1e-5f, "opak: alttaki ışıklı Quad yolda kararır, karışmaz");
                Same(1f, "ilk kare çekmecedeki ışık");
                Assert.AreEqual(1, light.transform.GetSiblingIndex(), "kâğıdın üstünde, mürekkebin altında");
                Assert.AreEqual(face.PostWorldPaper.gameObject.layer, light.gameObject.layer, "aynı katman");
                float elapsed = 0f;
                for (int i = 0; i < 60 && view.Toning; i++)
                {
                    view.Advance(dt);
                    elapsed += dt;
                    Same(Mathf.Clamp01(1f - elapsed / cross), "kare " + i);
                }
                Assert.IsFalse(view.Toning);
                Assert.LessOrEqual(elapsed, cross + 2f * dt, "crossfadeS içinde biter");
                Run();
                Same(0f, "elde");

                // İnişin geçişinde yeniden alış: görünen karışımdan sürer
                Assert.IsTrue(view.PutBack());
                Run();
                Assert.IsTrue(view.Settling);
                for (int i = 0; i < 6; i++) view.Advance(dt);
                float seen = view.Cover;
                Assert.That(seen, Is.InRange(0.1f, 0.9f), "geçişin ortası");
                Assert.IsTrue(view.ToHand());
                Same(1f - seen, "yeniden alış görünen paydan");

                // Geçişte bırakılan kâğıdın tonu sürer, sıçramaz
                for (int i = 0; i < 3; i++) view.Advance(dt);
                float at = view.DrawerLight;
                Assert.Greater(at, 0f);
                Assert.IsTrue(view.PutBack());
                Same(at, "bırakılan kare");
                Assert.IsTrue(view.Toning);

                view.HideNow();
                Assert.IsFalse(view.Toning, "gizlenince ton kalmaz");
                view.Bind(data, false);
                Assert.AreEqual(ShelterEventPaperView.Where.Tray, view.State);
                Assert.IsTrue(view.ToHand());
                Assert.IsFalse(view.Toning, "tepside ışık izi yok");
                Same(0f, "tepsiden");
            }
            finally
            {
                Object.DestroyImmediate(camGo);
                if (door != null) Object.DestroyImmediate(door);
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Ek 4 · E3 9c (S47, cevap Q3) ve 9b: elde (Hand) yüz tuvali bütün alt ağacıyla PostWorld katmanında, Quad kapalı, yüzün ışıksız kâğıdı
        /// açık; tepsiye oturunca eski katman ve ışıklı Quad. 9 düzeltmesi (doğrulayıcı bulgu 1): ele gelirken ve dönerken de PostWorld (ışıklı
        /// Quad K8D'nin dolgusuz ışığında kararıyordu); örtünün kazancı kare kare çekmecedeki parlaklıktan (<c>shelterEvent.paper.drawerGain</c>)
        /// eldekine ve geri kayar, sıçramaz. K8D el yerleşiminin eğimi (rollDeg) kâğıdın kamera ekseni çevresindeki dönüşü. Ek 4 · E4 7b (K8R
        /// uç karesi): inişte çapraz geçiş: örtücülük (<see cref="ShelterEventPaperView.Cover"/>) ele alışta ve yolda 1; tepsiye oturduktan
        /// sonra (durum Tray, PostWorld sürer) <c>shelterEvent.motion.crossfadeS</c> içinde 1 → 0, (1 − t/crossfadeS)² (kare başına ≤ 2·dt /
        /// crossfadeS), sonra eski katman ve ışıklı Quad; elde geçiş yok; geçişte yeniden alınan kâğıt da ele alış gibi anında 1; ışıklı
        /// Quad yalnız örtücülük 1'in altındayken açık; yüzün kâğıdı ve örtü aynı örtücülükle. Çapasız dosyalama (tepsiye iner ve gizlenir)
        /// geçişsiz.
        /// </summary>
        [Test]
        public void View_Hand_PostWorldLayer_AndRoll()
        {
            var root = PrefabUtility.LoadPrefabContents(PaperPrefab);
            var camGo = new GameObject("Kamera", typeof(Camera));
            try
            {
                var view = root.GetComponent<ShelterEventPaperView>();
                var face = root.GetComponent<ShelterEventPaperFace>();
                var cam = camGo.GetComponent<Camera>();
                cam.transform.SetPositionAndRotation(new Vector3(0, 1.3f, -0.6f), Quaternion.Euler(10f, 20f, 0f));
                view.View = cam;
                var sim = Ready();
                Open(sim, "konvoy");
                view.Bind(ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi()), false);
                var canvas = face.FaceRect.GetComponent<Canvas>();
                var quad = root.transform.Find("Paper").GetComponent<Renderer>();
                int world = canvas.gameObject.layer, postWorld = Mathf.RoundToInt(SiginakTheme.Active.NumberOf("map.paper.layer", 8));
                Assert.AreEqual(ShelterEventPaperView.Where.Tray, view.State);
                Assert.IsTrue(quad.enabled, "tepside ışıklı Quad");
                Assert.IsFalse(view.PostWorld);

                view.SetHandLayout(new Vector2(0.297f, 0.6705f), 0.5602f, 0.5f);
                var shade = view.Shade;
                Assert.IsNotNull(shade, "örtüyü süren MapPaperShade bağlı");
                Assert.AreSame(root.GetComponent<MapPaperShade>(), shade, "kökteki MapPaperShade");
                float drawer = ShelterEventPaperView.DrawerGain;
                Assert.AreEqual(SiginakTheme.Active.NumberOf("shelterEvent.paper.drawerGain", -1), drawer, 1e-5f, "çekmecedeki parlaklık tokendan");
                Assert.That(drawer, Is.InRange(0.5f, 1f));
                float cross = ShelterEventPaperView.CrossfadeS, step = 1f / 60f / cross + 1e-4f, settleStep = 2f * step;
                Assert.AreEqual(SiginakTheme.Active.NumberOf("shelterEvent.motion.crossfadeS", -1), cross, 1e-5f, "çapraz geçiş tokendan");
                Assert.That(cross, Is.InRange(0.05f, 0.4f));
                Assert.AreEqual(0f, view.Cover, 1e-5f, "tepside örtücülük 0 (PostWorld yok)");
                // Örtücülüğün izleri: görünümün değeri yüzün kâğıdına (alfa × örtücülük) ve örtüye (çarpan) aynen gider; Quad yalnız < 1'de
                void Covered(string at)
                {
                    Assert.AreEqual(view.Cover, face.PostWorldCover, 1e-5f, at + ": yüzün örtücülüğü");
                    Assert.AreEqual(view.Cover, shade.Opacity, 1e-5f, at + ": örtünün çarpanı");
                    Assert.AreEqual(ShelterEventPaperFace.PostWorldPaperColour.a * view.Cover, face.PostWorldPaper.color.a, 1e-4f, at + ": kâğıdın alfası");
                    Assert.AreEqual(view.Cover < 1f, quad.enabled, at + ": ışıklı Quad yalnız örtücülük 1'in altındayken");
                }
                Assert.IsTrue(view.ToHand());
                Assert.AreEqual(ShelterEventPaperView.Where.ToHand, view.State);
                Assert.IsTrue(view.PostWorld && face.PostWorld, "ele gelirken de PostWorld");
                Assert.AreEqual(1f, view.Cover, 1e-5f, "ele alışta örtücülük geçmez: ilk karede 1");
                Covered("ilk kare");
                Assert.IsFalse(quad.enabled, "yolda ışıklı Quad kapalı");
                Assert.AreEqual(1f, shade.HoldWeight, 1e-5f, "ilk karede çekmecedeki parlaklık");
                Assert.AreEqual(drawer, shade.EffectiveGain, 1e-4f);
                float lastGain = shade.EffectiveGain, lastCover = view.Cover, elapsed = 0f;
                for (int i = 0; i < 40 && view.State == ShelterEventPaperView.Where.ToHand; i++)
                {
                    view.Advance(1f / 60f);
                    elapsed += 1f / 60f;
                    Assert.IsTrue(view.PostWorld, "ele gelirken PostWorld: kare " + i);
                    Covered("ele gelirken kare " + i);
                    Assert.AreEqual(1f, view.Cover, 1e-5f, "ele gelirken örtücülük 1: kare " + i);
                    Assert.GreaterOrEqual(shade.EffectiveGain, lastGain - 1e-5f, "parlaklık ele gelirken azalmaz: kare " + i);
                    Assert.LessOrEqual(shade.EffectiveGain - lastGain, 0.1f, "tek karede sıçramaz: kare " + i);
                    lastGain = shade.EffectiveGain;
                }
                Assert.IsTrue(view.PostWorld && face.PostWorld, "elde PostWorld");
                Assert.AreEqual(1f, view.Cover, 1e-5f, "elde örtücülük 1");
                Assert.IsFalse(view.Settling, "ele varışta geçiş yok");
                for (int i = 0; i < 12; i++) view.Advance(1f / 60f);
                Assert.AreEqual(1f, view.Cover, 1e-5f, "elde beklerken örtücülük 1");
                Assert.IsFalse(quad.enabled, "elde Quad kapalı");
                Assert.IsTrue(canvas.GetComponentsInChildren<Transform>(true).All(x => x.gameObject.layer == postWorld), "tuvalin bütün alt ağacı PostWorld");
                Assert.IsTrue(face.PostWorldPaper.gameObject.activeInHierarchy, "ışıksız kâğıt açık");
                var rel = Quaternion.Inverse(cam.transform.rotation) * root.transform.rotation;
                Assert.AreEqual(0.5f, Mathf.DeltaAngle(0f, rel.eulerAngles.z), 1e-3f, "K8D eğimi +0,5°");

                Assert.AreEqual(0f, shade.HoldWeight, 1e-5f, "elde pozun kazancı");

                Assert.IsTrue(view.PutBack());
                Assert.IsTrue(view.PostWorld && !quad.enabled, "dönerken de PostWorld (örtücülük 1)");
                Assert.AreEqual(1f, view.Cover, 1e-5f);
                lastGain = shade.EffectiveGain;
                for (int i = 0; i < 40 && view.Moving; i++)
                {
                    view.Advance(1f / 60f);
                    if (!view.Moving) break;
                    Assert.IsTrue(view.PostWorld, "dönerken PostWorld: kare " + i);
                    Covered("dönerken kare " + i);
                    Assert.AreEqual(1f, view.Cover, 1e-5f, "yolda örtücülük 1 (geçiş inişten sonra): kare " + i);
                    Assert.LessOrEqual(shade.EffectiveGain, lastGain + 1e-5f, "dönerken çekmecedeki parlaklığa iner: kare " + i);
                    Assert.LessOrEqual(lastGain - shade.EffectiveGain, 0.1f, "tek karede sıçramaz: kare " + i);
                    lastGain = shade.EffectiveGain;
                }
                Assert.AreEqual(drawer, lastGain, 0.02f, "son yol karesi çekmecedeki parlaklıkta");
                // İnişten sonra dinlenme yerinde çapraz geçiş: durum Tray, PostWorld sürer, örtücülük 1 → 0
                Assert.AreEqual(ShelterEventPaperView.Where.Tray, view.State, "tepsiye oturdu");
                Assert.IsTrue(view.Settling && view.PostWorld, "inişin geçişi: hâlâ PostWorld");
                Assert.AreEqual(1f, view.Cover, 1e-5f, "inişin ilk karesinde örtücülük 1");
                Covered("iniş");
                lastCover = view.Cover;
                elapsed = 0f;
                int settle = 0;
                for (int i = 0; i < 40 && view.Settling; i++)
                {
                    view.Advance(1f / 60f);
                    elapsed += 1f / 60f;
                    if (!view.Settling) break;
                    settle++;
                    Assert.AreEqual(ShelterEventPaperView.Where.Tray, view.State, "geçişte durum Tray: kare " + i);
                    Covered("inişin geçişi kare " + i);
                    Assert.LessOrEqual(view.Cover, lastCover + 1e-5f, "örtücülük inişte artmaz: kare " + i);
                    Assert.LessOrEqual(lastCover - view.Cover, settleStep, "örtücülük kare başına ≤ 2·dt / crossfadeS: kare " + i);
                    float rest = Mathf.Clamp01(1f - elapsed / cross);
                    Assert.AreEqual(rest * rest, view.Cover, 1e-4f, "örtücülük (1 − t/crossfadeS)²: kare " + i);
                    lastCover = view.Cover;
                }
                Assert.Greater(settle, 3, "inişin geçiş kareleri");
                Assert.LessOrEqual(lastCover, step, "geçişin son karesinde örtücülük ≈ 0 (ışıklı Quad'a sıçramasız)");
                Assert.LessOrEqual(elapsed, cross + 2f / 60f, "geçiş crossfadeS içinde biter");
                Assert.AreEqual(0f, view.Cover, 1e-5f, "tepside örtücülük 0");
                Assert.AreEqual(1f, shade.Opacity, 1e-5f, "PostWorld dışında örtünün çarpanı 1");
                Assert.AreEqual(ShelterEventPaperView.Where.Tray, view.State);
                Assert.IsFalse(view.PostWorld, "tepside ışıklı");
                Assert.AreEqual(0f, shade.HoldWeight, 1e-5f, "PostWorld dışında ağırlık 0");
                Assert.IsTrue(quad.enabled, "tepside Quad açık");
                Assert.IsTrue(canvas.GetComponentsInChildren<Transform>(true).All(x => x.gameObject.layer == world), "eski katman");

                // İnişin geçişinde yeniden alış: ele alış gibi anında 1 (aynı karede lamba söner; yolda karışım sıçrıyordu)
                Assert.IsTrue(view.ToHand());
                for (int i = 0; i < 40 && view.Moving; i++) view.Advance(1f / 60f);
                Assert.IsTrue(view.PutBack());
                for (int i = 0; i < 40 && view.Moving; i++) view.Advance(1f / 60f);
                Assert.IsTrue(view.Settling, "ikinci iniş: geçiş");
                for (int i = 0; i < 4; i++) view.Advance(1f / 60f);
                float mid = view.Cover;
                Assert.That(mid, Is.InRange(0.2f, 0.9f), "geçişin ortası");
                Assert.IsTrue(view.ToHand(), "geçişte yeniden alınır");
                Assert.IsFalse(view.Settling);
                Assert.AreEqual(1f, view.Cover, 1e-5f, "yeniden alışın ilk karesinde örtücülük 1 (ele alış gibi)");
                Covered("yeniden alışın ilk karesi");
                for (int i = 0; i < 40 && view.Moving; i++)
                {
                    view.Advance(1f / 60f);
                    Covered("yeniden alış kare " + i);
                    Assert.AreEqual(1f, view.Cover, 1e-5f, "yeniden alışta örtücülük 1: kare " + i);
                }

                // Dosyalama (çapasız: tepsiye iner ve gizlenir): yolda örtücülük 1, inişte gizlenir
                Assert.AreEqual(ShelterEventPaperView.Where.Hand, view.State);
                Assert.AreEqual(1f, view.Cover, 1e-5f, "elde örtücülük 1 (ikinci)");
                view.FileToDrawer();
                Assert.AreEqual(ShelterEventPaperView.Where.Filing, view.State);
                Assert.AreEqual(1f, view.Cover, 1e-5f, "dosyalamanın ilk karesinde örtücülük 1");
                int filing = 0;
                for (int i = 0; i < 40 && view.Moving; i++)
                {
                    view.Advance(1f / 60f);
                    if (!view.Moving) break;
                    filing++;
                    Covered("dosyalanırken kare " + i);
                    Assert.AreEqual(1f, view.Cover, 1e-5f, "yolda örtücülük 1: kare " + i);
                }
                Assert.Greater(filing, 3, "dosyalama yol kareleri");
                Assert.AreEqual(ShelterEventPaperView.Where.Hidden, view.State, "çapasız dosyalama gizler (geçişsiz)");
                Assert.IsFalse(view.Settling, "gizlenen kâğıtta geçiş yok");
                Assert.IsFalse(quad.enabled, "gizli kâğıtta Quad kapalı");
                view.ResetHandLayout();
                Assert.AreEqual(-1.5f, view.HandRoll, 1e-4f, "K8D dışında el eğimi −1,5");
            }
            finally
            {
                Object.DestroyImmediate(camGo);
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Ek 4 · E3 9 düzeltmesi (doğrulayıcı bulgu 2): karar izi (KARARA BAĞLANDI · seçenek; ödülde SEÇİLDİ) satır yazılarını (ad, GÜVENLİ,
        /// BEDEL, RİSK, kit, kapalı gerekçe ve izi), notu ve KARAR kutusunu örtmez. ER2 (konvoy, kabul) dahil 14 türün her açık satırı ve
        /// ödüllü her bölgenin iki satırı seçilip damgalanınca; TR ve EN. 145,2 mm'lik kâğıtta 139 px'lik KARAR kutusu satırlara yaklaştığı
        /// için iz çoğunlukla kutunun soluna basılır (<see cref="ShelterEventPaperFace"/> <c>LayoutStamp</c>).
        /// </summary>
        [Test]
        public void Face_Stamp_ClearOfRowText_TrAndEn([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var root = PrefabUtility.LoadPrefabContents(PaperPrefab);
            try
            {
                var face = root.GetComponent<ShelterEventPaperFace>();
                var view = root.GetComponent<ShelterEventPaperView>();
                var bad = new System.Collections.Generic.List<string>();
                int n = 0;
                void Check(ShelterEventPaperData d, string what)
                {
                    face.Bind(d);
                    face.ShowStamp(true, false);
                    Assert.IsTrue(face.Stamp.gameObject.activeSelf, what + ": iz görünür");
                    var corners = new Vector3[4];
                    face.Stamp.GetWorldCorners(corners);
                    var stamp = corners.Select(c => view.PaperMm(c)).ToArray();
                    var box = face.ConfirmRect;
                    if (Overlaps(stamp, Corners(box))) bad.Add(what + ": KARAR kutusu");
                    var texts = new System.Collections.Generic.List<TMP_Text> { face.Note };
                    for (int i = 0; i < face.RowCount; i++)
                        texts.AddRange(new[] { face.RowName(i), face.RowSafe(i), face.RowCost(i), face.RowRisk(i), face.RowKit(i), face.RowClosed(i), face.RowStampText(i) });
                    foreach (var t in texts)
                    {
                        if (t == null || !t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) continue;
                        t.ForceMeshUpdate(true, true);
                        var b = t.textBounds;
                        if (b.size == Vector3.zero) continue;
                        var q = new[] { b.min, new Vector3(b.max.x, b.min.y), b.max, new Vector3(b.min.x, b.max.y) }
                            .Select(c => view.PaperMm(t.transform.TransformPoint(c))).ToArray();
                        if (Overlaps(stamp, q)) bad.Add(what + ": " + t.name + " \"" + t.text + "\"");
                    }
                    n++;
                }
                var sim = Ready();
                foreach (string kind in ShelterEventData.Kinds)
                {
                    Open(sim, kind);
                    int rows = ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi()).Rows.Count;
                    for (int pick = 0; pick < rows; pick++)
                    {
                        var d = ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi());
                        if (!d.Rows[pick].Enabled) continue;
                        d.Rows[pick].Selected = true;
                        d.ConfirmReady = true;
                        d.Note = sim.ShelterEventPrintCheck();
                        d.StampLines = ShelterEventSnapshotBuilder.StampLines(kind, d.Rows[pick].Id);
                        Check(d, lang + " " + kind + " · " + d.Rows[pick].Id);
                    }
                }
                // Sunucu ödülü (aynı yüz; ikinci sütun ETKİ)
                var so = new SerializedObject(face);
                so.FindProperty("showRiskHeader").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                foreach (var region in GameData.Regions.Select(r => r.Id))
                {
                    var (recipe, perk) = FacilityGear.Reward(region);
                    if (recipe == null || perk == null) continue;
                    var rs = FacilityDeskKit.New();
                    FacilityDeskKit.Reward(rs, region, null);
                    foreach (string sel in new[] { FacilityGear.ChoiceRecipe, FacilityGear.ChoicePerk })
                    {
                        var d = FacilityRewardText.Paper(rs, sel);
                        if (d == null) continue;
                        var row = d.Rows.FirstOrDefault(r => r.Selected);
                        d.StampLines = FacilityRewardText.StampLines(row);
                        Check(d, lang + " ödül " + region + " · " + sel);
                    }
                }
                Assert.Greater(n, 20, "denetlenen durum");
                Assert.IsEmpty(bad, "iz yazıyı örtüyor:\n" + string.Join("\n", bad));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static Vector2[] Corners(Rect r) => new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax) };

        /// <summary>İki dışbükey dörtgen kesişir mi (ayırıcı eksen; kenara değmek kesişme sayılmaz).</summary>
        static bool Overlaps(Vector2[] a, Vector2[] b)
        {
            foreach (var poly in new[] { a, b })
                for (int i = 0; i < poly.Length; i++)
                {
                    var e = poly[(i + 1) % poly.Length] - poly[i];
                    var axis = new Vector2(-e.y, e.x);
                    float aMin = float.MaxValue, aMax = float.MinValue, bMin = float.MaxValue, bMax = float.MinValue;
                    foreach (var p in a) { float v = Vector2.Dot(p, axis); aMin = Mathf.Min(aMin, v); aMax = Mathf.Max(aMax, v); }
                    foreach (var p in b) { float v = Vector2.Dot(p, axis); bMin = Mathf.Min(bMin, v); bMax = Mathf.Max(bMax, v); }
                    if (aMax <= bMin + 1e-4f || bMax <= aMin + 1e-4f) return false;
                }
            return true;
        }

        /// <summary>
        /// Ek 4 · E3 9d: aynı yüz sunucu ödülünde (ikinci sütun ETKİ, üçüncü başlıksız): ödülü olan her bölgede iki satır, satır seçili ve
        /// seçimsiz, TR ve EN, taşma yok.
        /// </summary>
        [Test]
        public void Face_ServerReward_Fits_TrAndEn([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var root = PrefabUtility.LoadPrefabContents(PaperPrefab);
            try
            {
                var face = root.GetComponent<ShelterEventPaperFace>();
                var so = new SerializedObject(face);
                so.FindProperty("showRiskHeader").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                face.ColCost.text = "ETKİ";
                face.Header.text = "KYGA · SUNUCU ÖDÜLÜ";
                int n = 0;
                foreach (var region in GameData.Regions.Select(r => r.Id))
                {
                    var (recipe, perk) = FacilityGear.Reward(region);
                    if (recipe == null || perk == null) continue;
                    var sim = FacilityDeskKit.New();
                    FacilityDeskKit.Reward(sim, region, null);
                    foreach (string sel in new[] { null, FacilityGear.ChoiceRecipe, FacilityGear.ChoicePerk })
                    {
                        var d = FacilityRewardText.Paper(sim, sel);
                        if (d == null) continue;
                        face.Bind(d);
                        Assert.IsFalse(face.Overflowing, lang + " " + region + " " + (sel ?? "seçimsiz") + ": taşma (alt " + face.ContentBottomMm + " mm, KARAR " + face.ConfirmRect.yMin + ")");
                        n++;
                    }
                }
                Assert.Greater(n, 0, "ödüllü bölge");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void Face_FitsAllKinds_TrAndEn_AndMapsRowsAndConfirm([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var root = PrefabUtility.LoadPrefabContents(PaperPrefab);
            try
            {
                var face = root.GetComponent<ShelterEventPaperFace>();
                var view = root.GetComponent<ShelterEventPaperView>();
                Assert.IsNotNull(face);
                Assert.IsNotNull(view);
                Assert.IsFalse(view.HitArea.enabled, "kaydedilmiş prefab'da çarpıştırıcı kapalı");
                // Rev6 3.18: üç sütun; Ek 4 · E3 9b: 240 × 145,2 mm (shelterEvent.paper.heightMm; Quad, tuval, çarpıştırıcı aynı ölçü)
                float hMm = SiginakTheme.Active.NumberOf("shelterEvent.paper.heightMm", -1);
                Assert.AreEqual(145.2f, hMm, 1e-4f, "kâğıdın boyu tokendan");
                Assert.AreEqual(new Vector2(240, hMm), face.SizeMm);
                Assert.AreEqual(240f, face.FaceRect.sizeDelta.x, 1e-3f, "yüz tuvali 240 mm");
                Assert.AreEqual(hMm, face.FaceRect.sizeDelta.y, 1e-3f);
                Assert.AreEqual(hMm / 2000f, face.FaceRect.localPosition.y, 1e-6f, "tuval kâğıdın üst kenarında");
                Assert.AreEqual(0.24f, root.transform.Find("Paper").localScale.x, 1e-5f, "Quad 0,24 m");
                Assert.AreEqual(hMm / 1000f, root.transform.Find("Paper").localScale.y, 1e-6f);
                var box = (BoxCollider)view.HitArea;
                Assert.AreEqual(0.24f, box.size.x, 1e-5f, "çarpıştırıcı 0,24 m");
                Assert.AreEqual(hMm / 1000f, box.size.y, 1e-6f);
                Assert.AreEqual("SEÇENEK", face.ColDecision.GetComponent<DeskLocText>().Source);
                Assert.AreEqual("BEDEL", face.ColCost.GetComponent<DeskLocText>().Source);
                Assert.IsNotNull(face.ColRisk, "RİSK başlığı bağlı");
                Assert.AreEqual("RİSK", face.ColRisk.GetComponent<DeskLocText>().Source);
                Assert.IsTrue(face.ShowRiskHeader, "prefab'da RİSK başlığı açık (sunucu ödülü örneği kapatır)");
                var sim = Ready();
                foreach (string kind in ShelterEventData.Kinds)
                {
                    Open(sim, kind);
                    var d = ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi());
                    d.Rows[0].Selected = true;
                    d.ConfirmReady = true;
                    d.Note = sim.ShelterEventPrintCheck();
                    d.StampLines = ShelterEventSnapshotBuilder.StampLines(kind, d.Rows[0].Id);
                    face.Bind(d);
                    face.ShowStamp(true, false);
                    Assert.IsFalse(face.Overflowing, lang + " " + kind + ": taşma (alt " + face.ContentBottomMm + " mm)");
                    if (face.Compact) TestContext.WriteLine(lang + " " + kind + ": sıkı yerleşim (alt " + face.ContentBottomMm.ToString("0.0") + " mm)");
                    Assert.AreEqual(d.Rows.Count, face.RowCount);
                    for (int i = 0; i < d.Rows.Count; i++) Assert.AreEqual(i, face.RowAt(face.RowRect(i).center), kind + " satır " + i);
                    Assert.IsTrue(face.ConfirmContains(face.ConfirmRect.center));
                    Assert.AreEqual(-1, face.RowAt(face.ConfirmRect.center), "KARAR kutusu satır değildir");
                    if (lang == DeskLang.En)
                        foreach (var t in face.Texts.Where(x => x.gameObject.activeSelf && !string.IsNullOrEmpty(x.text)))
                        {
                            // Sabit etiketler edit modda kaynak metinle kalır (DeskLocText yalnız Play'de çevirir): çevirisi denetlenir
                            var loc = t.GetComponent<DeskLocText>();
                            string text = loc != null ? DeskLoc.Instance.T(loc.Source) : t.text;
                            foreach (var p in sim.Board.People) text = text.Replace(p.Name, "");
                            Assert.IsFalse(text.Any(c => "çğıöşüÇĞİÖŞÜ".IndexOf(c) >= 0), kind + ": EN'de Türkçe harf: " + t.name + " = " + t.text);
                        }
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
