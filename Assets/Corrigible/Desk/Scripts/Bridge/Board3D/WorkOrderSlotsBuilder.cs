using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// İş emri formunun girdi yuvaları, çıktı kutusu, EKSİK damgası ve "← defterden" notu (Rev6 A3 · K4). <see cref="PlanningBoardSnapshotBuilder"/>
    /// formu (<c>FillOrder</c>) kurduktan sonra çağırır. Yuvalar tarifin girdileri sırasıyla her birim bir yuva (en çok
    /// <see cref="BoardLayout.OrderSlotCount"/>; fazlası son yuvanın ipucunda "+n"): ayrılan birim fişiyle dolu
    /// (<see cref="BoardDropRules.ChipCount"/> sırası: önce üretime konan, sonra ayrılan), serbest varsa boş ("depodan"), yoksa eksik
    /// ("depoda 0"); başlamış emirde hepsi ödendi (fiş yok). Saf okuma: Core durumunu değiştirmez, RNG çekmez, komut yazmaz.
    /// </summary>
    public static class WorkOrderSlotsBuilder
    {
        public static void Fill(OrderData d, Simulation sim, PlanningBoardState board, bool editable, DeskLang lang)
        {
            if (d == null) return;
            d.Slots.Clear();
            d.OutputName = d.OutputLine = d.MissingStamp = string.Empty;
            // "← defterden" yalnız TARİF kutusu boşken (tarif kartı beklenirken); kart konunca kaybolur
            d.BookNote = editable && d.State == OrderState.Empty ? Loc.T("← defterden") : string.Empty;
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
            d.OutputName = recipe.Name ?? string.Empty;

            // ---------------- yuvalar (tarifin girdi sırası; tür içi sıra j)
            var used = new Dictionary<string, int>();
            var free = new Dictionary<string, int>();
            int overflow = 0;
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
                    if (d.Slots.Count >= BoardLayout.OrderSlotCount) { overflow++; continue; }
                    used.TryGetValue(k, out int j);
                    used[k] = j + 1;
                    var slot = new OrderSlotData { Kind = k, KindLabel = label };
                    if (order.Started)
                    {
                        slot.State = OrderSlotState.Filled;
                        slot.Paid = true;
                        slot.Hint = Loc.T("ödendi");
                    }
                    else if (j < held)
                    {
                        slot.State = OrderSlotState.Filled;
                        slot.ChipId = BoardUiState.ChipId(k, staged + j);
                        slot.Hint = string.Empty;
                    }
                    else if (free[k] > 0)
                    {
                        slot.State = OrderSlotState.Empty;
                        slot.Hint = Loc.T("depodan");
                        free[k]--;
                    }
                    else
                    {
                        slot.State = OrderSlotState.Missing;
                        slot.Hint = Loc.F("depoda {0}", 0);
                    }
                    d.Slots.Add(slot);
                }
            }
            if (overflow > 0 && d.Slots.Count > 0)
            {
                var last = d.Slots[d.Slots.Count - 1];
                last.Hint = string.IsNullOrEmpty(last.Hint) ? Loc.F("+{0}", overflow) : Loc.F("{0} · {1}", last.Hint, Loc.F("+{0}", overflow));
            }

            // ---------------- çıktı satırı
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

            // ---------------- EKSİK damgası (serbesti 0 olan girdi; başlamış emirde yok)
            d.MissingStamp = !order.Started && d.Slots.Any(x => x.State == OrderSlotState.Missing) ? Loc.T("EKSİK") : string.Empty;
        }
    }
}
