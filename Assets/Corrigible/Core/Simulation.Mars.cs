using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Mars finali (Docs/MARS-FINALI-TASARIMI.md): kartlı oyunda on iki bölge özgürleşince son şalterin mührü kırılır (oyun bitmez;
    /// alarm donar), şalter çekilince (<see cref="PullLastSwitch"/>) LODESTAR'ın yörünge istasyonu açılır: harekât bölgesi
    /// <see cref="GameData.MarsId"/> olur, üç kanat bugünkü baskın emriyle sırayla verilir (<c>liberation_raid</c>, sektör "mars_n"),
    /// kaybedilen kanat yeniden denenir. Her vardiya kapanışı İFŞA'yı 1 artırır (<see cref="AdvanceFinalExposure"/>). Çekirdek
    /// (üçüncü kanadın hedefi) düşünce <c>silme</c>. Eski oda yolunda (kartlı pano yok) son şalter yoktur; 12/12 bugünkü gibi biter.
    /// Okuyucular çekim yapmaz.
    /// </summary>
    public sealed partial class Simulation
    {
        /// <summary>Son şalterin ve Mars finalinin yolu: kartlı pano ve kabul tezgâhı var (eski oda yolunda yok).</summary>
        public bool FinalPath => Board != null && Admission != null;

        /// <summary>On iki bölgenin hepsi özgür.</summary>
        public bool AllRegionsFree => S.Liberation != null && S.Liberation.Regions.Count > 0 && S.Liberation.Regions.All(r => r.Completed);

        /// <summary>Son şalter çekildi, final sürüyor (Mars'ın kanatları açık).</summary>
        public bool MarsOpen => S.Liberation?.Mars != null && S.Liberation.Mars.Sectors.Count > 0;

        /// <summary>Mars'ın alınan kanat sayısı (0–3); final açık değilse 0.</summary>
        public int MarsWingsTaken => MarsOpen ? S.Liberation.Mars.CapturedCount : 0;

        /// <summary>
        /// YZ alarmı donmuş mu: kartlı oyunda on iki bölge özgürken ya da final açıkken yeni kuşatma ve karşı saldırı gelmez (finalin
        /// savunma baskını yok). Önceden kurulmuş kuşatmanın kararı bugünkü gibi verilir; bırakılan kanat 12/12'yi bozar, alarm yeniden işler.
        /// </summary>
        bool AlarmFrozen => FinalPath && (MarsOpen || AllRegionsFree);

        /// <summary>Finali açar (şalterin damgası): Mars'ın üç kanadı (01 ve 02 yağma, 03 sunucu; çekirdek), harekât bölgesi Mars, hazır
        /// ekipler Mars'ta; plan defteri ilk kanadın odasını öğretir (Ek 5: kanadın tek odası, saldırı odası), dinleme puanı harcanır.
        /// Çekim yapmaz.</summary>
        void OpenMars()
        {
            var mars = new LiberationRegionState { Id = GameData.MarsId };
            for (int i = 0; i < 3; i++) mars.Sectors.Add(new LiberationSectorState
            {
                Id = GameData.MarsId + "_" + (i + 1), Region = GameData.MarsId, Index = i, MissionKind = i < 2 ? "loot" : "server",
            });
            S.Liberation.Mars = mars;
            S.Liberation.CurrentRegion = GameData.MarsId;
            foreach (var t in S.Teams.Where(TeamReady)) t.At = GameData.MarsId;
            if (Facility != null && Facility.Perks.Contains(FacilityGear.PlanBook)) LearnFacilityRoom(FacilityMaps.RoomId(mars.Sectors[0].Id, FacilityMaps.AttackIndex));
            SpendFacilityIntel();
        }

        /// <summary>Kapanışın finali: final açıkken İFŞA 1 artar (neden "mars"; eşikte bugünkü "konum çözüldü" uyarısı ve düşüş). Olaylar
        /// kapalıyken bir şey yapmaz. <see cref="AdvanceShelterEndings"/>'ten hemen önce çalışır. Çekim yapmaz.</summary>
        void AdvanceFinalExposure()
        {
            if (!MarsOpen || !ShelterEventsOn || S.Ending != null) return;
            ChangeExposure(B.finalExposurePerShift, "mars", null);
        }
    }
}
