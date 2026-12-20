using System;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// KARAKTER GELİŞTİRME yuvalarının verisi (Ek 5 · Ek5-F9; <see cref="BoardSnapshot.Development"/>).
    /// <see cref="PlanningBoardSnapshotBuilder"/> kişi kartlarından sonra çağırır. Dolu yuvada HAREKET'te kişinin HAR'ı, CAN'da can tavanı
    /// (<c>MaxHp</c>) ve gelişimin vereceği değer (Core <c>AdvanceDevelopment</c> ile aynı formül; bırakma önizlemesi
    /// <see cref="BoardPreviewText"/> de), tamamlanan kapanış (<c>ResidentState.Growth</c>); boş yuvada "kişi sürükle". Kazanç ve kapanış sayısı
    /// Balance'tan (<c>boardDevelop*</c>). Saf okuma: RNG çekmez, komut yazmaz.
    /// </summary>
    public static class DevelopmentSlotsBuilder
    {
        public static void Fill(BoardSnapshot s, Simulation sim, PlanningBoardState board)
        {
            if (s == null || sim == null || board == null) return;
            var b = sim.B;
            bool watch = BoardDropRules.WatchOpen(sim);
            for (int i = 0; i < s.Development.Length; i++)
            {
                bool move = i == 0;
                int gain = Math.Max(0, move ? b.boardDevelopMove : b.boardDevelopHp);
                var d = new DevelopmentData
                {
                    Job = move ? PlanningBoardData.DevelopMove : PlanningBoardData.DevelopHp,
                    Title = move ? Loc.F("HAREKET +{0}", gain) : Loc.F("CAN +{0}", gain),
                    Need = Math.Max(1, b.boardDevelopShifts),
                };
                s.Development[i] = d;
                var p = BoardDropRules.Occupant(board, d.Job, watch);
                if (p == null)
                {
                    d.EmptyHint = Loc.T("kişi sürükle");
                    continue;
                }
                d.PersonId = p.Id;
                d.ValueFrom = move ? Loc.F("HAR {0}", p.Move) : Loc.F("CAN {0}", p.MaxHp);
                d.ValueTo = DeskFormat.Int(move ? Math.Min(Math.Max(p.Move, b.boardMaxFieldMove), p.Move + gain) : p.MaxHp + gain);
                d.Done = Math.Min(Math.Max(0, p.Growth), d.Need);
                d.Note = Loc.T("bu vardiya çalışmaz");
            }
        }
    }
}
