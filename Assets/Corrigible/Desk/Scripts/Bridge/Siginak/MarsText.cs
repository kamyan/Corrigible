using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Mars finalinin sunum metinleri (Docs/MARS-FINALI-TASARIMI.md §2): son YZ'nin teleks satırı, CRT ipucu, görev fişinin görevi ve
    /// operasyon raporunun cümlesi. Mars ve son YZ'nin adı yalnız final açıkken (<see cref="Simulation.MarsOpen"/>) geçer. Saf ve salt
    /// okunur; bütün metinler o anki dilde.
    /// </summary>
    public static class MarsText
    {
        /// <summary>Final açık mı (son şalter çekildi).</summary>
        public static bool On(Simulation sim) => sim != null && sim.MarsOpen;

        /// <summary>On iki bölge özgür, şalter henüz çekilmedi (kartlı oyun): mührü kırık şalter bekliyor.</summary>
        public static bool SealBroken(Simulation sim) => sim != null && sim.FinalPath && sim.AllRegionsFree && !sim.MarsOpen;

        /// <summary>Bölge Mars mı.</summary>
        public static bool Is(string regionId) => regionId == GameData.MarsId;

        /// <summary>Son YZ'nin teleks durumu: adı (iki dilde aynı).</summary>
        public static string TelexStatus => GameData.Mars.Ai;

        /// <summary>Şalterin damgasından sonra hattın öbür ucundan gelen satır.</summary>
        public static string WakeLine => Loc.T("Hat açık. On ikisini susturdunuz; ben sizi buradan da duyuyorum.");

        /// <summary>Final sürerken CRT'nin ipucu ("YÖRÜNGE HATTI · KANAT 2/3"); final açık değilse null.</summary>
        public static string CrtHint(Simulation sim)
            => On(sim) ? Loc.F("YÖRÜNGE HATTI · KANAT {0}/3", System.Math.Min(3, sim.MarsWingsTaken + 1)) : null;

        /// <summary>Görev fişinin görev satırı (Mars kanadı): 01 ve 02 ikmal sandığı, 03 çekirdek; şart hatırlatması.</summary>
        public static string SlipTask(LiberationSectorState next)
            => next.MissionKind == "loot"
                ? Loc.T("İkmal sandığını yağmala; ekibi kilide ulaştır. Ağırlık yok: itilen süzülür; fırtınada siperde dur.")
                : Loc.F("{0}'ın çekirdeğini yık. Ağırlık yok: itilen süzülür; fırtınada siperde dur.", GameData.Mars.Ai);

        /// <summary>Operasyon raporunun cümlesi (Mars kanadı kazanıldı): kalan kanat ya da çekirdeğin düşüşü.</summary>
        public static string Sentence(LiberationRegionState mars)
        {
            int left = mars.Sectors.Count - mars.CapturedCount;
            if (left <= 0) return Loc.T("Çekirdek düştü. Hat kesildi; Mars susuyor.");
            return left == 1 ? Loc.T("Sıradaki modül açıldı: geriye çekirdek kaldı.") : Loc.F("Sıradaki modül açıldı: geriye {0} kanat kaldı.", left);
        }
    }
}
