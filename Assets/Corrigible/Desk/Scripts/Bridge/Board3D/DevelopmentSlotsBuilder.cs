using System;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// KARAKTER GELİŞTİRME yuvalarının verisi (Rev6 S25, K4; <see cref="BoardSnapshot.Development"/>, <see cref="BoardSnapshot.DevelopHint"/>).
    /// <see cref="PlanningBoardSnapshotBuilder"/> kişi kartlarından sonra çağırır. Dolu yuvada kişinin adı ve mesleği, değer önce → sonra
    /// (Core <c>AdvanceDevelopment</c> ile aynı formül; <see cref="BoardPreviewText"/>'in bırakma önizlemesiyle aynı), geçen kapanış
    /// (<c>ResidentState.Growth</c>) ve kalan; boş yuvada kazanç ve "kişi sürükle". Kazanç Balance'tan
    /// (<c>boardDevelopMove/Hp</c>; "HAREKET +{0}", "CAN +{0}", BoardPreviewText ile aynı). Saf okuma: RNG çekmez, komut yazmaz.
    /// </summary>
    public static class DevelopmentSlotsBuilder
    {
        public static void Fill(BoardSnapshot s, Simulation sim, PlanningBoardState board)
        {
            if (s == null || sim == null || board == null) return;
            var b = sim.B;
            int need = Math.Max(1, b.boardDevelopShifts);
            // Kazançlar Balance'tan (boardDevelopMove/Hp); ikisi eşitse ipucu tek sayı yazar
            int moveGain = Math.Max(0, b.boardDevelopMove), hpGain = Math.Max(0, b.boardDevelopHp);
            s.DevelopHint = moveGain == hpGain
                ? Loc.F("kişiyi sürükle · {0} kapanış sonra kalıcı +{1}", need, moveGain)
                : Loc.F("kişiyi sürükle · {0} kapanış sonra kalıcı artış", need);
            bool watch = BoardDropRules.WatchOpen(sim);
            for (int i = 0; i < s.Development.Length; i++)
            {
                bool move = i == 0;
                string job = move ? PlanningBoardData.DevelopMove : PlanningBoardData.DevelopHp;
                int gain = Math.Max(0, move ? b.boardDevelopMove : b.boardDevelopHp);
                var d = new DevelopmentData
                {
                    Job = job,
                    Title = move ? Loc.F("HAREKET +{0}", gain) : Loc.F("CAN +{0}", gain),
                    Sub = move ? Loc.T("HAR") : Loc.T("en çok CAN"),
                    ShiftWord = Loc.T("VARDİYA"),
                    Need = need,
                    EmptyHint = string.Empty,
                };
                var p = BoardDropRules.Occupant(board, job, watch);
                if (p != null)
                {
                    d.PersonId = p.Id;
                    d.Who = Loc.F("{0} · {1}", p.Name, Loc.T(p.Profession));
                    if (move)
                    {
                        d.ValueFrom = Loc.F("HAR {0}", p.Move);
                        d.ValueTo = Loc.F("→ {0}", Math.Min(Math.Max(p.Move, b.boardMaxFieldMove), p.Move + gain));
                    }
                    else
                    {
                        d.ValueFrom = Loc.F("CAN {0}", p.MaxHp);
                        d.ValueTo = Loc.F("→ {0}", p.MaxHp + gain);
                    }
                    d.Done = Math.Min(Math.Max(0, p.Growth), need);
                    d.Remain = Loc.F("{0} kapanış kaldı", need - d.Done);
                    d.Note = Loc.T("bu vardiya çalışmaz");
                }
                else
                {
                    d.PersonId = null;
                    d.Who = Loc.T("kimse yok");
                    d.ValueFrom = move ? Loc.T("HAREKET") : Loc.T("CAN tavanı");
                    d.ValueTo = Loc.F("+{0}", gain);
                    d.Done = 0;
                    d.Remain = Loc.F("{0} kapanış", need);
                    d.Note = Loc.T("bırakınca sayaç başlar");
                    d.EmptyHint = Loc.T("kişi sürükle");
                }
                s.Development[i] = d;
            }
        }
    }
}
