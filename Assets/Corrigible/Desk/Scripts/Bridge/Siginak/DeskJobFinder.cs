using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>Odada sıradaki iş (ilk saatler planı, aşama 1).</summary>
    public enum DeskJob
    {
        /// <summary>İşaret edilecek iş yok (baskın, son, kâğıdı henüz gelmemiş karar).</summary>
        None,
        /// <summary>Girdisi eksik iş emri: baskını ve kapanışı durdurur.</summary>
        Order,
        /// <summary>Pano planında başka bir aksaklık (görevini yapamayan kişi, dolu depo, kadroda ayrı tutulan iki kişi).</summary>
        Plan,
        /// <summary>Kadroda boş yer var ve yerine geçebilecek biri de var.</summary>
        Crew,
        /// <summary>Bölge bitti, yeni cephe seçilmedi.</summary>
        Front,
        /// <summary>Ekip hazır, baskın verilebilir.</summary>
        Raid,
        /// <summary>Bu vardiyada yapılacak başka iş kalmadı: vardiya kapanır.</summary>
        Shift,
        /// <summary>Devir fişi basıldı, EVRAK'a konmadı.</summary>
        Receipt,
        /// <summary>Sığınak olayı karar bekliyor (kapanışı durdurur); kâğıdı kapıdaki çekmecededir.</summary>
        Event,
        /// <summary>Bölgenin sunucu ödülü seçilmedi (sonraki baskını durdurur); kâğıdı kapıdaki çekmecededir.</summary>
        Reward,
        /// <summary>Ders: kadroda zırhsız biri, depoda sahipsiz zırh var.</summary>
        Equip,
        /// <summary>Ders: kadroda zırhsız biri var, zırhın malzemesi ve üreticisi hazır.</summary>
        Armor,
        /// <summary>Ders: Gözetim cebi boş; sıradaki odanın planı kapalı (ya da yeni bölge seçilmek üzere).</summary>
        Watch,
        /// <summary>Ders: kapıdan yeni gelen biri boşta, Gelişim yuvası boş.</summary>
        Develop,
    }

    /// <summary>İşaretin nesnesi: sıradaki işin o bakıştan görünen yeri.</summary>
    public enum CueSpot { None, Region, Candidates, SlipAction, SquadAction, FrontAction, ShelterKey, DeskKey, Cover, Lever, Receipt, Order, Crew, BackPlate,
        // Aşama 4 (sayılar sahnede saklı: yenisi yalnız sona)
        DoorKey, Drawer, DrawerSwitch, PaperRows, PaperConfirm, ArmorSlot, Book, Recipe, Material, Plate, WatchPocket, DevelopSlot, ExposureGauge, AlarmGauge, TracedPerson,
        // Eldeki devir fişinin yeri (SonSalter_IlkSaatler PROMPT §3)
        Evrak }

    /// <summary>
    /// Sıradaki işi bulan tek yer (ilk saatler planı, aşama 1 ve 4; Docs/ILK-SAATLER-PLANI.md). Simülasyonu yalnız okur; hiçbir şeyi kilitlemez, yalnız
    /// <see cref="SiginakCue"/>'nun hangi nesneyi yakacağını söyler. Oyuncunun bir işi bildiği kayıttan anlaşılır (<see cref="Known"/>).
    /// <para>Dersler (aşama 4; <see cref="Lesson"/>) isteğe bağlı pano işleridir: ihtiyaç doğunca bir kez araya girerler, iki kez yapılınca bir daha
    /// çıkmazlar. Hiçbiri oyunu durduran bir işin önüne geçmez.</para>
    /// </summary>
    public static class DeskJobFinder
    {
        /// <summary>Bir işi bu kadar kez yapmış oyuncu onu biliyor sayılır.</summary>
        public const int KnownAfter = 2;

        /// <summary>
        /// Sıradaki iş. Sıra: karar bekleyen olay → seçilmemiş ödül (ikisi de kapıda) → oyunu durduran plan (fiş basıldıktan sonra da bozulabilir, o
        /// zaman fiş dosyalanmaz) → basılı fiş → depodaki zırh ve Gözetim (baskından önce işe yarar) → yeni cephe → baskın → eksik kadro → zırh üretimi
        /// ve Gelişim (vardiya kapanınca olur) → vardiyanın kapanışı. <paramref name="passed"/>: bu vardiya çağrısı yanıtsız kalan dersler.
        /// </summary>
        public static DeskJob Find(Simulation sim, ICollection<DeskJob> passed = null)
        {
            if (sim?.Board == null || sim.S.Ending != null || sim.S.Raid != null) return DeskJob.None;
            if (sim.PendingShelterEvent != null) return DeskJob.Event;
            if (!string.IsNullOrEmpty(sim.Facility?.PendingReward)) return DeskJob.Reward;
            if (sim.BoardPlanCheck() != null) return OrderShort(sim) ? DeskJob.Order : DeskJob.Plan;
            if (sim.Board.Printed) return DeskJob.Receipt;
            var next = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
            if (next == null)
            {
                // On iki bölge özgür: sıradaki iş son şalterdir, onun kendi mührü ve teleksi var
                if (sim.AllRegionsFree) return DeskJob.None;
                bool front = sim.LiberationFrontier.Any(id => sim.SelectLiberationRegionCheck(id) == null);
                if (front && Offered(sim, DeskJob.Watch, passed)) return DeskJob.Watch;
                // Gözetim çalışıyor ama daha puanı yok: önce vardiya kapanırsa yeni cephenin planı seçildiği an açılır (bu vardiya baskın zaten yok)
                if (front && !(WatchWillPay(sim) && !sim.S.Teams.Any(Simulation.TeamReady))) return DeskJob.Front;
                return Evening(sim, passed);
            }
            if (sim.LiberationRaidCheck(next.Id) == null)
                return Offered(sim, DeskJob.Equip, passed) ? DeskJob.Equip : Offered(sim, DeskJob.Watch, passed) ? DeskJob.Watch : DeskJob.Raid;
            // Bu vardiya bırakılan kanada baskın verilemez: kadro tam olsa da iş vardiyayı kapatmaktır
            if (sim.S.Teams.Any(Simulation.TeamReady) && !sim.YieldedToday(next.Id) && sim.PlanningRaidCheck() != null && CrewPossible(sim))
                return sim.PlanningSquad().Count < PlanningBoardData.FieldJobs.Length ? DeskJob.Crew : DeskJob.Plan;
            return Evening(sim, passed);
        }

        /// <summary>Baskın bitti: karşılığı vardiya kapanınca alınan dersler, sonra şalter.</summary>
        static DeskJob Evening(Simulation sim, ICollection<DeskJob> passed)
        {
            foreach (var lesson in EveningLessons) if (Offered(sim, lesson, passed)) return lesson;
            return DeskJob.Shift;
        }

        static readonly DeskJob[] EveningLessons = { DeskJob.Equip, DeskJob.Watch, DeskJob.Armor, DeskJob.Develop };

        // ---------- Dersler (aşama 4) ----------

        /// <summary>Zırhın eşya ve tarif kimliği.</summary>
        public const string Armor = "armor";

        /// <summary>İsteğe bağlı pano işi mi: çağrısı yanıtsız kalırsa o vardiya bir daha çıkmaz.</summary>
        public static bool Lesson(DeskJob job) => job >= DeskJob.Equip;

        static bool Offered(Simulation sim, DeskJob job, ICollection<DeskJob> passed) => (passed == null || !passed.Contains(job)) && !Learned(sim, job) && Needed(sim, job);

        /// <summary>Oyuncu bu dersi <see cref="KnownAfter"/> kez uyguladı mı (komut geçmişinden).</summary>
        static bool Learned(Simulation sim, DeskJob job) => job switch
        {
            DeskJob.Equip => Done(sim, "board_equip", c => !string.IsNullOrEmpty(c.b)),
            DeskJob.Armor => Done(sim, "board_queue", c => c.a == Armor),
            DeskJob.Watch => Done(sim, "board_assign", c => c.b == BoardLayout.WatchJob),
            DeskJob.Develop => Done(sim, "board_develop", null),
            _ => false,
        };

        static bool Done(Simulation sim, string kind, System.Func<SavedCommand, bool> which) =>
            sim.Record != null && sim.Record.commands.Count(c => c.kind == kind && (which == null || which(c))) >= KnownAfter;

        /// <summary>İhtiyaç bugün var mı ve oyuncu onu şimdi giderebilir mi.</summary>
        static bool Needed(Simulation sim, DeskJob job)
        {
            switch (job)
            {
                case DeskJob.Equip: return FreeArmor(sim) != null && BareRaider(sim) != null;
                // İlk vardiyanın dersi baskındır: üretim V.002'de açılır
                case DeskJob.Armor: return sim.S.Day >= 1 && FreeArmor(sim) == null && BareRaider(sim) != null && CanMakeArmor(sim);
                case DeskJob.Watch: return WatchPays(sim) && !sim.Board.People.Any(p => p.Alive && p.Job == BoardLayout.WatchJob) &&
                    sim.Board.People.Any(p => p.Job == "rest" && sim.AssignResidentCheck(p.Id, BoardLayout.WatchJob) == null);
                case DeskJob.Develop: return FreeTrack(sim) >= 0;
                default: return false;
            }
        }

        /// <summary>Kadroda zırhı olmayan ve zırh taşıyabilecek ilk kişi (cep sırasıyla); yoksa null.</summary>
        public static ResidentState BareRaider(Simulation sim)
        {
            var bare = sim?.Board == null ? null : sim.PlanningSquad().FirstOrDefault(s => s.Armor == 0 && sim.Board.Equipment.Count(e => e.OwnerId == s.PersonId) < PlanningBoardData.MaxItems);
            return bare == null ? null : sim.Board.Person(bare.PersonId);
        }

        /// <summary>Depodaki sahipsiz zırhın en yenisi (yığının en üstünde çizilen, sürüklenebilen kart); yoksa null.</summary>
        public static BoardEquipment FreeArmor(Simulation sim) =>
            sim?.Board?.Equipment.LastOrDefault(e => e.Kind == Armor && string.IsNullOrEmpty(e.OwnerId) && e.Charges > 0 && !e.Bound);

        /// <summary>Zırh bu vardiya sipariş edilse kapanışta çıkar mı: tezgâh boş, üretici ayakta, malzeme depoda.</summary>
        static bool CanMakeArmor(Simulation sim)
        {
            var recipe = sim.Board.Orders.Count > 0 ? null : sim.BoardRecipes.FirstOrDefault(r => r.Id == Armor);
            return recipe != null && recipe.Inputs.All(i => sim.BoardMaterialFree(i.Kind) >= i.Quantity) &&
                ProductionForecast.StopOf(sim, ProductionForecast.Producer(sim.Board), recipe) == ProductionStop.None;
        }

        /// <summary>
        /// Gözetim'in karşılığı var mı: ilk bölge bitti ve sıradaki odanın planı kapalı, ya da yeni cephe seçilecek ve biriken puan yok. İlk bölgede
        /// planlar zaten evraktan açılır.
        /// </summary>
        static bool WatchPays(Simulation sim)
        {
            if (sim.Facility == null || !sim.S.Liberation.Regions.Any(r => r.Completed)) return false;
            return sim.NextLiberationSector(sim.S.Liberation.CurrentRegion) != null ? sim.FacilityIntelTarget != null
                : sim.Facility.Intel < System.Math.Max(1, sim.B.facilityIntelCost) && !sim.Facility.Perks.Contains(FacilityGear.PlanBook);
        }

        /// <summary>Gözetim'de biri var ve vardiya kapanınca ilk puanı gelecek.</summary>
        static bool WatchWillPay(Simulation sim) => WatchPays(sim) && sim.Board.People.Any(p => p.Alive && p.Down <= 0 && p.Hp > 0 && p.Job == BoardLayout.WatchJob);

        /// <summary>Yeni gelenin kullanabileceği boş Gelişim yuvası (<see cref="PlanningBoardData.DevelopTracks"/> sırası); yoksa −1.</summary>
        public static int FreeTrack(Simulation sim)
        {
            if (sim?.Board == null || sim.Admission == null) return -1;
            foreach (var p in sim.Board.People)
            {
                if (p.Job != "rest") continue;
                var file = sim.Admission.File(p.Id);
                // Yeni gelen: kabul edildiği vardiya ve ertesi
                if (file == null || file.Founder || file.Departed || sim.S.Day - file.AcceptedShift > 1) continue;
                for (int i = 0; i < PlanningBoardData.DevelopTracks.Length; i++)
                    if (sim.DevelopResidentCheck(p.Id, PlanningBoardData.DevelopTracks[i]) == null) return i;
            }
            return -1;
        }

        /// <summary>İzi bulunan (sığınaktaki) ilk kişi; yoksa null.</summary>
        public static ResidentState Traced(Simulation sim) =>
            sim?.Board == null || sim.Admission == null ? null : sim.Board.People.FirstOrDefault(p => p.Alive && sim.Admission.File(p.Id) is { Departed: false, ClueCount: > 0 });

        /// <summary>Kapıdaki işi biliyor mu: belgeye <see cref="KnownAfter"/> kez karar vermiş, ya da adaylara <see cref="KnownAfter"/> kez yanıt vermiş.</summary>
        public static bool KnowsPapers(Simulation sim) => Count(sim, "event_decide") + Count(sim, "server_reward") >= KnownAfter;
        public static bool KnowsApplicants(Simulation sim) => Count(sim, "candidate_choose") + Count(sim, "candidate_pass") >= KnownAfter;
        static int Count(Simulation sim, string kind) => sim?.Record == null ? 0 : sim.Record.commands.Count(c => c.kind == kind);

        /// <summary>Başlamamış bir iş emrinin girdisi eksik mi (tam emir dolu depoda da planı durdurur; o eksik malzeme değildir).</summary>
        static bool OrderShort(Simulation sim) => sim.Board.Orders.Any(o => !o.Started && (sim.BoardRecipes.FirstOrDefault(r => r.Id == o.RecipeId)?
            .Inputs.Any(i => o.Reserves.Where(r => r.Kind == i.Kind).Sum(r => r.Quantity) != i.Quantity) ?? true));

        /// <summary>
        /// Baskına çıkabilecek üç kişi var mı: sağlıklı, serbest ve aralarında ayrı tutulan çift olmayan (yoksa baskın bu vardiya olmaz, iş
        /// vardiyayı kapatmaktır).
        /// </summary>
        static bool CrewPossible(Simulation sim)
        {
            var fit = sim.Board.People.Where(p => p.Alive && p.Down <= 0 && p.Hp > 0 && !p.Isolated && !p.Restricted &&
                sim.S.Day >= (sim.Admission?.File(p.Id)?.IdleUntil ?? -1)).Select(p => p.Id).ToList();
            bool Apart(string a, string b) => sim.ShelterEvents != null && sim.ShelterEvents.Feuds.Any(f => sim.S.Day < f.Until && (f.A == a && f.B == b || f.A == b && f.B == a));
            for (int i = 0; i < fit.Count; i++)
                for (int j = i + 1; j < fit.Count; j++)
                    for (int k = j + 1; k < fit.Count; k++)
                        if (!Apart(fit[i], fit[j]) && !Apart(fit[i], fit[k]) && !Apart(fit[j], fit[k])) return true;
            return false;
        }

        /// <summary>
        /// Oyuncu bu işi <see cref="KnownAfter"/> kez yaptı mı (kayıttan; ayrı kayıt tutulmaz): baskına çıkan haritayı, vardiya kapatan şalteri ve
        /// fişi, bölge bitiren cephe seçmeyi biliyordur. Oyunu durduran pano işleri hep gösterilir.
        /// </summary>
        public static bool Known(Simulation sim, DeskJob job)
        {
            switch (job)
            {
                case DeskJob.Raid: return sim.S.RaidLog.Count >= KnownAfter;
                case DeskJob.Shift:
                case DeskJob.Receipt: return sim.S.Day >= KnownAfter;
                // Seçilmeyi bekleyen cephe, biten bölgelerin sonuncusunundur
                case DeskJob.Front: return sim.S.Liberation.Regions.Count(r => r.Completed) > KnownAfter;
                default: return false;
            }
        }

        static readonly string OrderLine = Loc.N("Tezgâh bekliyor: iş emrinin malzemesi eksik."), PlanLine = Loc.N("Vardiya planında bir aksaklık var."),
            CrewLine = Loc.N("Kadroda boş yer var."), FrontLine = Loc.N("Bölge bizim. Yeni cephe daha seçilmedi."),
            RaidLine = Loc.N("Ekip hazır, hedef bekliyor."), ShiftLine = Loc.N("Bu vardiyanın işi bitti."),
            ReceiptLine = Loc.N("Devir fişi daktiloda, daha dosyalanmadı."),
            EquipLine = Loc.N("Depoda sahipsiz bir zırh, kadroda zırhsız biri var."), ArmorLine = Loc.N("Kadroda zırhsız biri var."),
            WatchLine = Loc.N("Gözetim boş, yeni bölgenin planı kapalı kalır."), DevelopLine = Loc.N("Yeni gelen boşta, Gelişim yuvası boş."),
            PaperLine = Loc.N("Kapıda okunmamış bir belge var."), SendLine = Loc.N("Karar çekmecede, dışarıya daha bildirilmedi."),
            ApplicantLine = Loc.N("Kapıda bekleyenler var.");

        /// <summary>Kapının satırları (işten bağımsız: gönderilmemiş karar ve adaylar kapanışı durdurmaz).</summary>
        public static string DoorLine(bool send, bool paper) => Loc.T(send ? SendLine : paper ? PaperLine : ApplicantLine);

        /// <summary>45 saniyenin teleks satırı (o anki dilde): durumu söyler, ne yapılacağını söylemez.</summary>
        public static string Line(DeskJob job) => job switch
        {
            DeskJob.Order => Loc.T(OrderLine),
            DeskJob.Plan => Loc.T(PlanLine),
            DeskJob.Crew => Loc.T(CrewLine),
            DeskJob.Front => Loc.T(FrontLine),
            DeskJob.Raid => Loc.T(RaidLine),
            DeskJob.Shift => Loc.T(ShiftLine),
            DeskJob.Receipt => Loc.T(ReceiptLine),
            DeskJob.Event => Loc.T(PaperLine),
            DeskJob.Reward => Loc.T(PaperLine),
            DeskJob.Equip => Loc.T(EquipLine),
            DeskJob.Armor => Loc.T(ArmorLine),
            DeskJob.Watch => Loc.T(WatchLine),
            DeskJob.Develop => Loc.T(DevelopLine),
            _ => null,
        };

        /// <summary>
        /// İşin <paramref name="pose"/> bakışından görünen nesnesi; görünen nesne yoksa <see cref="CueSpot.None"/> (yalnız satır).
        /// <paramref name="map"/>: harita bakışında haritanın kendi seçimi (açık fişin düğmesi, yoksa bölge).
        /// </summary>
        public static CueSpot Spot(DeskJob job, SiginakPose pose, bool coverOpen, CueSpot map)
        {
            bool room = pose == SiginakPose.Desk;
            // Kapıdaki kâğıdı KAPI tuşunun kendi lambası gösterir; başka bakışta ikinci bir ışık yanmaz
            if (job == DeskJob.Event || job == DeskJob.Reward) return room ? CueSpot.DoorKey : CueSpot.None;
            // Harita bakışında şalter, daktilo ve (fiş açıkken) SIĞINAK tuşu görünmez: haritada işi olmayan oyuncuyu MASA tuşu geri çağırır
            if (pose == SiginakPose.Map) return job == DeskJob.None ? CueSpot.None : job == DeskJob.Front || job == DeskJob.Raid ? map : CueSpot.DeskKey;
            if (pose == SiginakPose.Shelf)
                return job switch
                {
                    DeskJob.None or DeskJob.Plan => CueSpot.None,
                    DeskJob.Order => CueSpot.Order,
                    DeskJob.Crew => CueSpot.Crew,
                    DeskJob.Equip => CueSpot.Plate,
                    DeskJob.Armor => CueSpot.ArmorSlot,
                    DeskJob.Watch => CueSpot.WatchPocket,
                    DeskJob.Develop => CueSpot.DevelopSlot,
                    _ => CueSpot.BackPlate,
                };
            switch (job)
            {
                case DeskJob.Order:
                case DeskJob.Plan:
                case DeskJob.Equip:
                case DeskJob.Armor:
                case DeskJob.Watch:
                case DeskJob.Develop:
                case DeskJob.Crew: return room ? CueSpot.ShelterKey : CueSpot.None;
                case DeskJob.Front:
                case DeskJob.Raid: return room ? map : CueSpot.None;
                case DeskJob.Shift: return room || pose == SiginakPose.ShiftClose ? coverOpen ? CueSpot.Lever : CueSpot.Cover : CueSpot.None;
                case DeskJob.Receipt: return room ? CueSpot.Receipt : CueSpot.None;
                default: return CueSpot.None;
            }
        }
    }
}
