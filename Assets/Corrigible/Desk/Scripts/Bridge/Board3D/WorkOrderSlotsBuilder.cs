using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// İş emri formunun girdi yuvaları, ilerleme satırı ve damgası (Rev6 A3 · K4, Ek5-F6). <see cref="PlanningBoardSnapshotBuilder"/>
    /// formu (<c>FillOrder</c>) kurduktan sonra çağırır. Yuvalar tarifin girdileri sırasıyla her birim bir yuva (en çok
    /// <see cref="BoardLayout.OrderSlotCount"/>; oyunun en uzun tarifi dört birim): ayrılan birim fişiyle dolu
    /// (<see cref="BoardDropRules.ChipCount"/> sırası: önce üretime konan, sonra ayrılan), serbest varsa boş, yoksa eksik; başlamış emirde hepsi
    /// ödendi (fiş yok). Saf okuma: Core durumunu değiştirmez, RNG çekmez, komut yazmaz.
    /// </summary>
    public static class WorkOrderSlotsBuilder
    {
        public static void Fill(OrderData d, Simulation sim, PlanningBoardState board, bool editable, DeskLang lang)
        {
            if (d == null) return;
            d.Slots.Clear();
            d.OutputLine = string.Empty;
            if (d.State == OrderState.Empty)
            {
                d.DropHint = PlanningBoardSnapshotBuilder.OrderDropHint(OrderState.Empty, editable);
                return;
            }
            if (sim == null || board == null) return;
            var order = board.Orders.FirstOrDefault();
            if (order == null) return;
            var recipe = sim.BoardRecipes.FirstOrDefault(r => r.Id == order.RecipeId);
            if (recipe == null) return;

            // ---------------- yuvalar (tarifin girdi sırası; tür içi sıra j)
            var used = new Dictionary<string, int>();
            var free = new Dictionary<string, int>();
            foreach (var input in recipe.Inputs)
            {
                if (input == null || string.IsNullOrEmpty(input.Kind)) continue;
                string k = input.Kind;
                if (!free.ContainsKey(k)) free[k] = Math.Max(0, sim.BoardMaterialFree(k));
                int held = order.Started ? int.MaxValue : Math.Max(0, order.Reserves.Where(r => r.Kind == k).Sum(r => r.Quantity));
                int staged = Math.Max(0, BoardDropRules.Staged(board, k));
                string label = DeskText.Upper(PlanningBoardData.MaterialName(k), lang);
                for (int q = 0; q < input.Quantity; q++)
                {
                    if (d.Slots.Count >= BoardLayout.OrderSlotCount) break;
                    used.TryGetValue(k, out int j);
                    used[k] = j + 1;
                    var slot = new OrderSlotData { Kind = k, KindLabel = label };
                    if (order.Started)
                    {
                        slot.State = OrderSlotState.Filled;
                        slot.Paid = true;
                    }
                    else if (j < held)
                    {
                        slot.State = OrderSlotState.Filled;
                        slot.ChipId = BoardUiState.ChipId(k, staged + j);
                    }
                    else if (free[k] > 0)
                    {
                        slot.State = OrderSlotState.Empty;
                        free[k]--;
                    }
                    else slot.State = OrderSlotState.Missing;
                    d.Slots.Add(slot);
                }
            }
            // ---------------- ilerleme satırı
            int total = d.Slots.Count, filled = d.Slots.Count(x => x.State == OrderSlotState.Filled);
            switch (d.State)
            {
                case OrderState.Recipe:
                case OrderState.Missing:
                {
                    var waiting = new List<string>();
                    foreach (var x in d.Slots)
                        if (x.State != OrderSlotState.Filled && !waiting.Contains(x.KindLabel)) waiting.Add(x.KindLabel);
                    d.OutputLine = waiting.Count > 0
                        ? Loc.F("{0}/{1} hazır · {2} bekliyor", filled, total, PlanningBoardSnapshotBuilder.JoinPlus(waiting))
                        : Loc.F("{0}/{1} hazır", filled, total);
                    break;
                }
                case OrderState.Full: d.OutputLine = Loc.F("{0}/{1} hazır", total, total); break;
                case OrderState.Started: d.OutputLine = Loc.F("üretimde · {0}/{1}", d.Done, d.Turns); break;
                case OrderState.Stopped: d.OutputLine = d.StopReason ?? string.Empty; break;
            }

            d.Stamp = StampOf(d);
        }

        /// <summary>
        /// Formun damgası (Ek5-F6): depoda serbesti olmayan girdide EKSİK, girdiler ayrılınca HAZIR, başlamış emirde biten / toplam vardiya, duran
        /// emirde DURDU; depodan sürüklenebilecek girdi bekleniyorsa boş.
        /// </summary>
        public static string StampOf(OrderData d)
        {
            switch (d.State)
            {
                case OrderState.Stopped: return Loc.T("DURDU");
                case OrderState.Full: return Loc.T("HAZIR");
                case OrderState.Started: return Loc.F("{0}/{1}", d.Done, d.Turns);
                default: return d.Slots.Any(x => x.State == OrderSlotState.Missing) ? Loc.T("EKSİK") : string.Empty;
            }
        }
    }
}
