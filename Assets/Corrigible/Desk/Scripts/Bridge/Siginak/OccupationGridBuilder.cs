using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Son raporunun işgal ızgarası (Ek 4 · E3 adım 6, plan 6a, K23; tasarım FIN): on iki bölge × vardiya; k. sütun k. vardiyanın sonu
    /// (<c>S.Hist</c>'in <c>Day == k</c> noktasıyla aynı an), hücre "bölgenin bütün sektörleri alınmış mı" (<see cref="LiberationRegionState.Completed"/>).
    /// Simülasyonu yalnız okur: <c>S.RaidLog</c>, tesis kuşatma günlüğü (<c>Facility.Sieges</c>), <c>S.Moments</c>, <c>S.Hist</c> ve Mars.
    /// Core'a erişimci eklenmez; kayıt, komut ve RNG değişmez.
    /// <para>Yeniden kurma: harekât on iki bölgenin bütün sektörleri alınmamış başlar. Olaylar zaman sırasıyla (LINQ <c>OrderBy</c>, kararlı;
    /// canlı listeler sıralanmaz): alma = başarılı, savunma ve Mars dışı baskın kaydı, sütun <c>Day + 1</c>; düşüş, savunma açıkken
    /// (<see cref="Simulation.DefenseOn"/>, oyunun yolu) kuşatma günlüğünün "birak" / "kendi" / "dustu" girdisi, sütun <c>Closed + 1</c>
    /// (yalnız yeniden kurulan durumda alınmışsa: <c>YieldSector</c>'ın kalıbı). Aynı vardiyada önce almalar, sonra düşüşler. Savunma
    /// kapalı eski yolda düşüş baskın içi karşı saldırıdan (<c>LiberationReward.Counterattack</c>, sütun <c>Day + 1</c>) ya da anlardan
    /// ("yeniden işgal altında" anı, sektörü iki dilli eşlemeyle; sütunu <c>Day</c> ya da <c>Day + 1</c>: vardiya kapanışındaki alarm
    /// <c>Day</c>'de, vardiya ortası ve kapı <c>Day + 1</c>'de görünür) gelir; belirsiz an <c>S.Hist</c>'i tutturan sütuna yerleşir.</para>
    /// <para>Öz denetim: her sütunun işgal yüzdesi Core'un ifadesiyle (<c>Js.Round(100·açık/toplam·10)/10</c>) <c>Day == k</c>'lı
    /// <c>HistPoint.Real</c>'e, son sütun bugünkü <c>Completed</c>'a eşit olmalı. Tutmazsa ızgara yine çizilir (son sütun bugünkü
    /// durumdan), <see cref="Result.Verified"/> false ve geliştirme uyarısı (hata değil).</para>
    /// <para>Sütun sayısı (FIN-S5): son şalter çekildiyse ya da on iki bölge özgürse on iki bölgenin son olayının sütunu (Mars açıldıktan
    /// sonra düşüş yok); değilse <c>S.Day + 1</c>. Olay yoksa (doğrudan yazılmış durum) <c>S.Day + 1</c>; en az 1.</para>
    /// </summary>
    public static class OccupationGridBuilder
    {
        /// <summary>Yeniden kurulan ızgara.</summary>
        public sealed class Result
        {
            /// <summary>Sütun sayısı (n).</summary>
            public int Shifts;
            /// <summary>Satırlar ilk özgür kalış sırasıyla; hiç özgür olmayanlar bölge sırasıyla sonda (FIN-S6).</summary>
            public List<FinalGridRow> Rows = new List<FinalGridRow>();
            /// <summary>Her sütunda <c>S.Hist</c> ve son sütunda bugünkü durum tuttu.</summary>
            public bool Verified;
            /// <summary>Her sütunun yeniden kurulan işgal yüzdesi (<c>[k − 1]</c>), Core'un ifadesiyle.</summary>
            public double[] Occupation = Array.Empty<double>();
            /// <summary>Bütün yeniden işgal aralıkları (bir kez özgür olan bölgenin ardışık işgal sütunları), bitişe göre sıralı.</summary>
            public List<FinalGridEvent> Reoccupations = new List<FinalGridEvent>();
            /// <summary>Öz denetim tutmadıysa ilk nedeni (bilgi; yoksa null).</summary>
            public string Mismatch;
        }

        struct Change
        {
            public int Column, Order, Seq;
            public string Sector;
            public bool Capture;
        }

        /// <summary>Kuşatma günlüğünde kanadı düşüren sonuçlar (Core <c>Simulation.Siege.cs</c>): bırakıldı, kendiliğinden bırakıldı, savunma kaybedildi.</summary>
        static readonly HashSet<string> FallOutcomes = new HashSet<string> { "birak", "kendi", "dustu" };

        /// <summary>Izgarayı yeniden kurar (salt okunur).</summary>
        public static Result Build(Simulation sim)
        {
            var S = sim.S;
            var res = new Result();
            var regions = S.Liberation?.Regions ?? new List<LiberationRegionState>();
            var regionOf = new Dictionary<string, int>();
            for (int r = 0; r < regions.Count; r++)
                foreach (var s in regions[r].Sectors) regionOf[s.Id] = r;
            int total = regionOf.Count;

            // Olaylar (sütun, sıra: önce almalar, sonra düşüşler; aynı sırada kayıt sırası)
            var changes = new List<Change>();
            int seq = 0;
            foreach (var l in S.RaidLog)
                if (l.Success && l.Mode != Simulation.DefenseMode && l.Region != GameData.MarsId && l.SectorId != null && regionOf.ContainsKey(l.SectorId))
                    changes.Add(new Change { Column = l.Day + 1, Order = 0, Seq = seq++, Sector = l.SectorId, Capture = true });
            // Savunma kapalı yolun belirsiz anları: (gün, sektör)
            var loose = new List<(int Day, string Sector, int Seq)>();
            if (sim.DefenseOn)
            {
                foreach (var e in sim.Facility.Sieges)
                    if (e != null && FallOutcomes.Contains(e.Outcome) && e.Closed >= 0 && regionOf.ContainsKey(e.Sector))
                        changes.Add(new Change { Column = e.Closed + 1, Order = 1, Seq = seq++, Sector = e.Sector });
            }
            else
            {
                var bad = S.Moments.Where(m => m.Kind == "bad").Select(m => (m.Day, Sector: FinalReportBuilder.ReoccupiedSector(sim, m)?.Id))
                    .Where(x => x.Sector != null && regionOf.ContainsKey(x.Sector)).ToList();
                var used = new bool[bad.Count];
                foreach (var l in S.RaidLog)
                {
                    string hit = l.LiberationReward?.Counterattack;
                    if (string.IsNullOrEmpty(hit) || !regionOf.ContainsKey(hit)) continue;
                    changes.Add(new Change { Column = l.Day + 1, Order = 1, Seq = seq++, Sector = hit });
                    // Baskın içi karşı saldırının anı (aynı gün, aynı sektör) ayrıca sayılmaz
                    for (int i = 0; i < bad.Count; i++)
                        if (!used[i] && bad[i].Day == l.Day && bad[i].Sector == hit) { used[i] = true; break; }
                }
                for (int i = 0; i < bad.Count; i++)
                    if (!used[i]) loose.Add((bad[i].Day, bad[i].Sector, seq++));
            }

            // Sütun sayısı (FIN-S5)
            int now = S.Day + 1;
            int last = 0;
            foreach (var c in changes) last = Math.Max(last, c.Column);
            foreach (var x in loose) last = Math.Max(last, x.Day + 1);
            bool closed = sim.MarsOpen || sim.AllRegionsFree;
            int n = closed && last > 0 ? Math.Min(last, now) : now;
            n = Math.Max(1, n);
            res.Shifts = n;

            var hist = new Dictionary<int, double>();
            foreach (var h in S.Hist) hist[h.Day] = h.Real;
            int actualOpen = regions.Sum(r => r.Sectors.Count - r.CapturedCount);

            var ordered = changes.OrderBy(c => c.Column).ThenBy(c => c.Order).ThenBy(c => c.Seq).ToList();
            var pending = loose.OrderBy(x => x.Day).ThenBy(x => x.Seq).ToList();
            var captured = new HashSet<string>();
            var free = new bool[regions.Count, n];
            res.Occupation = new double[n];
            bool verified = true;
            int next = 0;
            int Open() => total - captured.Count;
            void Fall(string sector) => captured.Remove(sector);
            for (int k = 1; k <= n; k++)
            {
                while (next < ordered.Count && ordered[next].Column <= k)
                {
                    var c = ordered[next++];
                    if (c.Capture) captured.Add(c.Sector);
                    else Fall(c.Sector);   // yalnız alınmışsa (yoksa etkisiz)
                }
                // Belirsiz anlar: k = Day + 1 son fırsat; k = Day ise S.Hist'in istediği kadar
                for (int i = pending.Count - 1; i >= 0; i--)
                    if (pending[i].Day + 1 <= k) { Fall(pending[i].Sector); pending.RemoveAt(i); }
                if (pending.Count > 0)
                {
                    int target = hist.TryGetValue(k, out double real) ? (int)Math.Round(real * total / 100.0) : k == now ? actualOpen : -1;
                    for (int i = 0; i < pending.Count;)
                    {
                        if (pending[i].Day != k) { i++; continue; }
                        if (target >= 0 && Open() < target && captured.Contains(pending[i].Sector)) { Fall(pending[i].Sector); pending.RemoveAt(i); continue; }
                        i++;
                    }
                }
                for (int r = 0; r < regions.Count; r++) free[r, k - 1] = regions[r].Sectors.Count > 0 && regions[r].Sectors.All(s => captured.Contains(s.Id));
                double occ = total == 0 ? 0 : Js.Round(100.0 * Open() / total * 10) / 10;
                res.Occupation[k - 1] = occ;
                if (hist.TryGetValue(k, out double want) && occ != want && verified)
                {
                    verified = false;
                    res.Mismatch = $"sütun {k}: yeniden kurulan %{occ} ↔ S.Hist %{want}";
                }
            }
            // Son sütun bugünkü durum (tutmazsa bugünkü durumdan çizilir)
            for (int r = 0; r < regions.Count; r++)
            {
                if (free[r, n - 1] == regions[r].Completed) continue;
                if (verified) res.Mismatch = $"son sütun {n}: {regions[r].Id} yeniden kurulan {(free[r, n - 1] ? "özgür" : "işgal")} ↔ bugün {(regions[r].Completed ? "özgür" : "işgal")}";
                verified = false;
                free[r, n - 1] = regions[r].Completed;
            }
            res.Verified = verified;
            if (!verified) Debug.LogWarning("[OccupationGridBuilder] ızgara S.Hist ile tutmadı (" + res.Mismatch + "); son sütun bugünkü durumdan çizildi.");

            // Satırlar ve yeniden işgal aralıkları
            var rows = new List<FinalGridRow>();
            for (int r = 0; r < regions.Count; r++)
            {
                var row = new FinalGridRow { Id = regions[r].Id, Name = DeskText.Upper(sim.RegionName(regions[r].Id)), Free = new bool[n] };
                for (int k = 0; k < n; k++) row.Free[k] = free[r, k];
                row.FirstFree = Array.IndexOf(row.Free, true) + 1;
                rows.Add(row);
                bool wasFree = false;
                for (int k = 0; k < n; k++)
                {
                    if (row.Free[k]) { wasFree = true; continue; }
                    if (!wasFree) continue;
                    int from = k;
                    while (k + 1 < n && !row.Free[k + 1]) k++;
                    res.Reoccupations.Add(new FinalGridEvent { Region = row.Name, From = from + 1, To = k + 1, Span = Span(from + 1, k + 1) });
                }
            }
            res.Rows = rows.Where(x => x.FirstFree > 0).OrderBy(x => x.FirstFree).Concat(rows.Where(x => x.FirstFree == 0)).ToList();
            res.Reoccupations = res.Reoccupations.OrderBy(e => e.To).ThenBy(e => e.From).ToList();
            return res;
        }

        /// <summary>Olay notunun aralığı: "V.031–033 yeniden işgal" ya da tek vardiyada "V.031 yeniden işgal".</summary>
        public static string Span(int from, int to) =>
            from == to ? Loc.F("V.{0:000} yeniden işgal", from) : Loc.F("V.{0:000}–{1:000} yeniden işgal", from, to);

        /// <summary>
        /// FİNAL · MARS'ın kanatları (son şalter çekildiyse; değilse boş): alınan kanat (Mars'ın başarılı baskın kaydı) "KANAT n · V.0xx ✓",
        /// alınmayan "KANAT n" (FIN-S14).
        /// </summary>
        public static List<FinalWing> Wings(Simulation sim)
        {
            var list = new List<FinalWing>();
            if (!sim.MarsOpen) return list;
            var mars = sim.S.Liberation.Mars.Sectors;
            for (int i = 0; i < mars.Count; i++)
            {
                var sector = mars[i];
                var log = sim.S.RaidLog.LastOrDefault(l => l.Success && l.Region == GameData.MarsId && l.SectorId == sector.Id && l.Mode != Simulation.DefenseMode);
                bool done = log != null && sector.Captured;
                int shift = done ? log.Day + 1 : 0;
                list.Add(new FinalWing
                {
                    Index = sector.Index + 1, Shift = shift, Done = done,
                    Text = done ? Loc.F("KANAT {0} · V.{1:000} ✓", sector.Index + 1, shift) : Loc.F("KANAT {0}", sector.Index + 1),
                });
            }
            return list;
        }
    }
}
