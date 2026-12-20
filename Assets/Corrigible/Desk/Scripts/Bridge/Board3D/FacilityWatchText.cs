using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// GÖZETİM cebinin (tesis aşama 5, dinleme nöbeti; belge §7.2) görünür sözcükleri: dinleme puanı ve nöbetin açacağı pafta. Kaynak
    /// yalnız Core'un public okumaları: <c>sim.Facility.Intel</c>, <c>Balance.facilityIntelCost</c>, <c>Balance.facilityWatchIntel</c>
    /// ve <c>sim.FacilityIntelTarget</c> (bulunulan bölgenin sıradaki kanadında planı bilinmeyen ilk oda; G, A, H sırası). Saf okuma:
    /// durum değiştirmez, RNG çekmez, komut yazmaz.
    /// <para>Ek 5 (Ek5-A7a; Ek5-S54 ve S55 varsayılanları): kanadın tek paftası vardır (saldırı odası). Satırlar var olan anahtarları
    /// pafta numarası 1 ile yazar (<see cref="Sheet"/>; odanın dizini 3 değil); bir kapanış en çok bir pafta açar (sıradaki kanadın
    /// bilinmeyen odası kadar, Core'un <c>SpendFacilityIntel</c> döngüsü).</para>
    /// </summary>
    public static class FacilityWatchText
    {
        /// <summary>Harcanmamış dinleme puanı (simülasyonsuz ya da tesis durumu yokken 0).</summary>
        public static int Intel(Simulation sim) => BoardDropRules.WatchOpen(sim) ? Math.Max(0, sim.Facility?.Intel ?? 0) : 0;

        /// <summary>Bir planın bedeli (<c>facilityIntelCost</c>, en az 1; Core'un <c>SpendFacilityIntel</c> kuralı).</summary>
        public static int Cost(Simulation sim) => Math.Max(1, sim?.B?.facilityIntelCost ?? 1);

        /// <summary>
        /// Çalışan GÖZETİM görevlisinin bir kapanışta getirdiği puan (<c>facilityWatchIntel</c>; tesis aşama 9: Kulak kazanımı açıksa
        /// + <c>facilityEarIntel</c>, Core'un <c>AdvanceFacilityIntel</c>'i ile aynı).
        /// </summary>
        public static int Gain(Simulation sim) => Math.Max(0, sim?.B?.facilityWatchIntel ?? 0)
            + (sim?.Facility != null && sim.Facility.Perks.Contains(FacilityGear.Ear) ? Math.Max(0, sim.B.facilityEarIntel) : 0);

        /// <summary>Nöbetin açacağı oda; yoksa (bölge bitti, kanat biliniyor, bayrak kapalı) null.</summary>
        public static FacilityRoom Target(Simulation sim) => BoardDropRules.WatchOpen(sim) ? sim.FacilityIntelTarget : null;

        /// <summary>Nöbetin açacağı paftanın numarası: Ek 5'te kanadın tek paftası 1 (Ek5-S55 varsayılanı); açılacak oda yoksa 0.</summary>
        public static int Sheet(Simulation sim) => Target(sim) != null ? 1 : 0;

        /// <summary>
        /// GÖZETİM'in kutuları (Ek5-V261): bulunulan bölgenin kanatları sektör sırasıyla; true = planı biliniyor ya da kanat alınmış. Alınan kanat
        /// baskında öğrenildiği için bilinir (<c>LearnFacilityRoom</c>) ve düşse de bilinir kalır; oda raporu olmadan alınmış kanat (yalnız eski ya da
        /// elle kurulmuş durum) da dolu sayılır.
        /// </summary>
        public static IEnumerable<bool> Wings(Simulation sim)
        {
            var region = sim?.S?.Liberation != null ? sim.LiberationRegion(sim.S.Liberation.CurrentRegion) : null;
            return region == null ? Enumerable.Empty<bool>()
                : region.Sectors.Select(x => x.Captured || sim.FacilityKnown(FacilityMaps.RoomId(x.Id, FacilityMaps.AttackIndex)));
        }

        /// <summary>Sıradaki kanadın planı bilinmeyen paftaları (Ek 5: en çok 1); tesis yoksa 0.</summary>
        static int UnknownSheets(Simulation sim)
        {
            if (Target(sim) == null) return 0;
            var sector = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
            return sector == null ? 0 : sim.FacilityPlan.Wing(sector.Id).Count(r => !sim.FacilityKnown(r.Id));
        }

        /// <summary>Nöbet her kapanışta en az bir paftayı açar (puan bedele hemen yetişir; 2026-11-24'ten beri varsayılan): sayaç anlamsız,
        /// şerit doğrudan açılacak paftayı söyler.</summary>
        public static bool EveryShift(Simulation sim) => Gain(sim) >= Cost(sim);

        /// <summary>Bir kapanışın açacağı pafta sayısı (Core'un <c>SpendFacilityIntel</c> döngüsü: puan bedele yettikçe, sıradaki kanadın
        /// bilinmeyen odaları kadar); Kulak'la iki olabilir.</summary>
        public static int SheetsPerClose(Simulation sim)
        {
            if (Target(sim) == null) return 0;
            int n = (Intel(sim) + Gain(sim)) / Cost(sim);
            return Math.Max(0, Math.Min(n, UnknownSheets(sim)));
        }

        /// <summary>Kart şeridi (≤ 66 mm): her vardiya pafta açılıyorsa "Dinleme · PAFTA 1"; değilse (eski kayıtta bedel 3) "Dinleme 1/3";
        /// açılacak plan yoksa "Dinleme · bitti" (puan yine bir plan bedeline kadar birikir; üzerine gelme satırı "açılacak plan yok" der).</summary>
        public static string Strip(Simulation sim)
        {
            var room = Target(sim);
            if (room == null) return Loc.T("Dinleme · bitti");
            return EveryShift(sim) ? Loc.F("Dinleme · PAFTA {0}", Sheet(sim)) : Loc.F("Dinleme {0}/{1}", Intel(sim), Cost(sim));
        }

        /// <summary>Açılacak pafta: "sıradaki: PAFTA 1"; yoksa "açılacak plan yok".</summary>
        public static string Next(Simulation sim) => Target(sim) != null ? Loc.F("sıradaki: PAFTA {0}", Sheet(sim)) : Loc.T("açılacak plan yok");

        /// <summary>Kartın üzerine gelme satırı: "her vardiya bir pafta · sıradaki: PAFTA 1" (eski bedelde "dinleme 1/3 · sıradaki: PAFTA 1").
        /// Ek 5: kanadın tek paftası olduğu için bir vardiyanın sayısı bilinmeyen paftayla sınırlıdır (Kulak'la da bir).</summary>
        public static string Line(Simulation sim)
        {
            if (!EveryShift(sim) || Target(sim) == null) return Loc.F("dinleme {0}/{1} · {2}", Intel(sim), Cost(sim), Next(sim));
            int per = Math.Min(Gain(sim) / Cost(sim), UnknownSheets(sim));
            return per > 1 ? Loc.F("her vardiya {0} pafta · {1}", per, Next(sim)) : Loc.F("her vardiya bir pafta · {0}", Next(sim));
        }

        /// <summary>
        /// Bırakma önizlemesinin sonuç satırı, kapanıştan sonraki hâl: "kapanışta dinleme 0/3 → 1/3"; puan plan bedeline varıyorsa
        /// "kapanışta PAFTA 1 çıkar". Açılacak oda yokken puan bedelde durur (Core'un tavanı). Ek 5: tek pafta (Sheet).
        /// </summary>
        public static string CloseLine(Simulation sim)
        {
            int now = Intel(sim), cost = Cost(sim), gain = Gain(sim);
            var room = Target(sim);
            int sheets = SheetsPerClose(sim);
            if (room != null && sheets > 1) return Loc.F("kapanışta PAFTA {0}–{1} çıkar", Sheet(sim), Sheet(sim) + sheets - 1);
            if (room != null && gain > 0 && now + gain >= cost) return Loc.F("kapanışta PAFTA {0} çıkar", Sheet(sim));
            return Loc.F("kapanışta dinleme {0}/{1} → {2}/{1}", now, cost, Math.Min(now + gain, cost));
        }
    }
}
