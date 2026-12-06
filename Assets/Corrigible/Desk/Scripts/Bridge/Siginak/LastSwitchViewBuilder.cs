using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Son şalterin sunum metinleri (KOS aşama 6; Mars finali, Docs/MARS-FINALI-TASARIMI.md §2): kilit gerekçesi ("mühürlü · n/12 bölge",
    /// finalde kanat ve İFŞA), açıkken plakanın satırı ve BAĞLANTI EMRİ kâğıdı. Mars ve son YZ'nin adı şalter çekilene kadar geçmez.
    /// Saf ve salt okunur: yalnız Core'un public okuyucularından (<see cref="Simulation.LastSwitchCheck"/>, bölgeler, pano, ifşa) kurar;
    /// gizli kimliği, <c>EndReport</c>'u ve <c>VictoryTone</c>'u okumaz, çekim yapmaz, komut yazmaz. Bütün metinler o anki dilde.
    /// </summary>
    public static class LastSwitchViewBuilder
    {
        /// <summary>
        /// Emir kâğıdında içeridekilerin ad listesinin en çok karakteri ("… +n" kesimi); kâğıdın yerleşim ölçüsü olduğu için temada
        /// (<c>lastSwitch.order.namesMaxChars</c>), tema yoksa 170.
        /// </summary>
        public static int OrderNamesMaxChars => SiginakTheme.Active != null ? (int)SiginakTheme.Active.NumberOf("lastSwitch.order.namesMaxChars", 170) : 170;

        /// <summary>Son şalterin adı (plaka, teleks durumu): "SON ŞALTER" / "LAST SWITCH". Oyunun adı olan "SON ŞALTER" anahtarından ayrı.</summary>
        public static string SwitchName => LastSwitchPlate.Name;

        /// <summary>Kilidin anlık girdileri (sunumun durumu; simülasyon dışı).</summary>
        public struct LockInputs
        {
            /// <summary>Baskın sahnesi yüklü (Core'un <c>S.Raid</c>'i de ayrıca sınanır).</summary>
            public bool RaidLoaded;
            /// <summary>Rehber sürüyor (<c>SiginakTutorial.Active</c>).</summary>
            public bool Tutorial;
            /// <summary>Açılış ya da emir belgesi açık (<c>StoryHold</c>, <c>SiginakBriefing.Busy</c>).</summary>
            public bool Story;
            /// <summary>Masa meşgul: fiş, tutanak ya da kabul elde; rapor ya da ayarlar dolabı açık.</summary>
            public bool DeskBusy;
        }

        /// <summary>
        /// Kilit (ilk tutan kazanır): harekât bitti, baskın sürüyor, rehber sürüyor, belge açık, masa meşgul, Core'un gerekçesi (on iki
        /// bölge özgür değil: "mühürlü · n/12 bölge"; final sürüyor: "kanat n/3 · İFŞA n/eşik"). Kilit yoksa (null, null). Açık olay,
        /// kilitli plan ve basılmış fiş engel değildir (K6).
        /// </summary>
        public static (string plate, string line) Lock(Simulation sim, LockInputs ui)
        {
            if (sim == null) return (Loc.T("harekât bitti"), Loc.T("Harekât bitti."));
            if (sim.S.Ending != null) return (Loc.T("harekât bitti"), Loc.T("Harekât bitti."));
            if (sim.S.Raid != null || ui.RaidLoaded) return (Loc.T("baskın sürüyor"), Loc.T("Baskın sürüyor: son şalter çekilemez."));
            if (sim.MarsOpen) return (FinalPlate(sim), FinalLine(sim));
            if (ui.Tutorial) return (Loc.T("mühürlü · rehber"), Loc.T("Rehber bitene kadar son şalter mühürlü."));
            if (ui.Story) return (Loc.T("belge açık"), Loc.T("Önce açılış belgesini kapat."));
            if (ui.DeskBusy) return (Loc.T("masa meşgul"), Loc.T("Masa meşgul: önce elindeki kâğıdı bırak."));
            string why = sim.LastSwitchCheck();
            if (why == null) return (null, null);
            var lib = sim.S.Liberation;
            string plate = lib != null && !sim.AllRegionsFree
                ? Loc.F("mühürlü · {0}/{1} bölge", lib.Regions.Count(r => r.Completed), lib.Regions.Count)
                : Loc.T("mühürlü");
            return (plate, why);
        }

        /// <summary>
        /// Ek 4 · E4 4b: bekleyen karar (kuşatma ya da sunucu ödülü). <see cref="Simulation.LastSwitchCheck"/>'in on iki bölgeden sonraki iki
        /// yüklemiyle aynı ve aynı sırada (vadesi gelmemiş kuşatma da sayılır; <c>SiegeDecisionDue</c> değil). Metin karşılaştırmaz: her dilde
        /// doğru. Son şalterin görünüşü bununla "mühürlü" kalır (tasarımın KLSP'si: bant ve mühür takılı).
        /// </summary>
        public static bool DecisionPending(Simulation sim)
            => sim != null && (sim.PendingSiege != null || !string.IsNullOrEmpty(sim.Facility?.PendingReward));

        /// <summary>Kayıtta son şalter var: kartlı oyun ve final yolu (eski oda yolunda yok).</summary>
        public static bool HasSwitch(Simulation sim) => sim?.Board != null && sim.FinalPath;

        /// <summary>
        /// Ek 4 · E4 4b: <see cref="LastSwitchLook"/>'un girdileri (köprü her karede verir; testler aynı yolu kullanır). Sim'den yalnız okur:
        /// <c>MarsOpen</c>, <c>AllRegionsFree</c>, <see cref="DecisionPending"/>; şalterin evresi ve damga sunumdan.
        /// </summary>
        public static LastSwitchLook.Inputs LookInputs(Simulation sim, ShiftPhase phase, bool stamping)
        {
            bool has = HasSwitch(sim);
            return new LastSwitchLook.Inputs
            {
                HasSwitch = has,
                MarsOpen = has && sim.MarsOpen,
                AllRegionsFree = has && sim.AllRegionsFree,
                DecisionPending = has && DecisionPending(sim),
                Phase = phase,
                Stamping = stamping,
            };
        }

        /// <summary>Final sürerken plakanın kısa satırı: oynanacak kanat ve (olaylar açıksa) İFŞA ("kanat 2/3 · İFŞA 4/6").</summary>
        public static string FinalPlate(Simulation sim)
        {
            int wing = System.Math.Min(3, sim.MarsWingsTaken + 1);
            int threshold = sim.B.exposureThreshold;
            return sim.Shelter != null && sim.B.shelterEventsEnabled && threshold > 0
                ? Loc.F("kanat {0}/3 · İFŞA {1}/{2}", wing, sim.Shelter.Exposure, threshold)
                : Loc.F("kanat {0}/3", wing);
        }

        /// <summary>Final İFŞA'yı her vardiya artırır mı (Core'un kapısı: sığınak olayları açık ve artış sıfırdan büyük).</summary>
        public static bool FinalExposureRises(Simulation sim) => sim != null && sim.Shelter != null && sim.B.shelterEventsEnabled && sim.B.finalExposurePerShift > 0;

        /// <summary>Final sürerken üzerine gelme satırı.</summary>
        public static string FinalLine(Simulation sim)
            => FinalExposureRises(sim)
                ? Loc.F("Hat açık: her vardiya İFŞA {0} artar. Mars'ta {1} kanat kaldı.", sim.B.finalExposurePerShift, 3 - sim.MarsWingsTaken)
                : Loc.F("Hat açık. Mars'ta {0} kanat kaldı.", 3 - sim.MarsWingsTaken);

        /// <summary>Şalter açıkken (on iki bölge özgür) plakanın satırı, üzerine gelme satırı ve kırmızı mürekkep (geri alınmaz karar).</summary>
        public static (string plate, string line, bool alarm) Variant(Simulation sim)
            => (Loc.T("açık · çek"), Loc.T("Mühür kırıldı: şalter kesilen son hattı açar. Bu karar geri alınmaz."), true);

        /// <summary>
        /// BAĞLANTI EMRİ kâğıdı (emir belgesinin düzeninde, manila dosyasız): kurtarılan bölgeler, hattın bedeli (her vardiya İFŞA),
        /// içeridekiler (canlı panodan ad ve sedye; kimlik yok); son satır "Bu karar geri alınmaz." Mars'ın adı geçmez.
        /// </summary>
        public static BriefingData Order(Simulation sim)
        {
            var lib = sim.S.Liberation;
            var people = sim.Board != null ? sim.Board.People.Where(p => p.Alive).ToList() : new List<ResidentState>();
            var names = people.Select(p => p.Down > 0 ? Loc.F("{0} (sedyeyle)", p.Name) : p.Name).ToList();
            int free = lib.Regions.Count(r => r.Completed), sectors = lib.Regions.Sum(r => r.CapturedCount);
            string cost = FinalExposureRises(sim)
                ? Loc.F("Hat açıkken sığınak ağa bağlı kalır: her vardiya İFŞA {0} artar. Baskın yine telsiz ve ozalit paftayla oynanır.", sim.B.finalExposurePerShift)
                : Loc.T("Hat açıkken sığınak ağa bağlı kalır. Baskın yine telsiz ve ozalit paftayla oynanır.");
            string verdict = Loc.F("{0}\n{1}", cost,
                Loc.T("Damgalamadan vazgeç: Esc ya da sağ tık."));
            return new BriefingData
            {
                Agency = Loc.T("KYGA · SIĞINAK 07"),
                Number = Loc.F("EMİR NO. V.{0:000}-S", sim.S.Day + 1),
                Title = Loc.T("BAĞLANTI EMRİ"),
                ToLabel = Loc.T("KİME"),
                To = Loc.T("Sığınak 07 kadrosu"),
                ReLabel = Loc.T("KONU"),
                Re = Loc.T("Son şalter · kesilen son hattın açılması"),
                Stamp = Loc.T("SON"),
                Paragraphs = new[]
                {
                    Loc.F("Kurtarılan: {0} bölge, {1} sektör. Şalter, YZ'lerin kesilen son hattını yeniden açar; hattın öbür ucundaki son YZ uyanır.", free, sectors),
                    Loc.F("İçeridekiler ({0}): {1}", people.Count, FinalReportBuilder.Names(names, OrderNamesMaxChars)),
                    verdict,
                },
                Closing = Loc.T("Bu karar geri alınmaz."),
                SignOffice = Loc.T("SIĞINAK 07 · KOMUTA"),
                SignLine = Loc.F("Vardiya {0:000} · analog hat", sim.S.Day + 1),
                Received = Loc.T("BAĞLANDI"),
                Action = Loc.T("DAMGALA"),
                Reading = false,
                NoDossier = true,
                HasSave = false,
                TabTitle = string.Empty, TabSummary = string.Empty, TabHint = string.Empty, NoSave = string.Empty,
            };
        }
    }
}
