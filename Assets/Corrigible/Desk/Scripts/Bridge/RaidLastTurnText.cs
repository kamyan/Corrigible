using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Son turun onayında yazan satırlar (Ek5-E10; metin_karari.md §5 ve §5.1). Yalnız okur: kimin kapıya yetiştiğini <see cref="Baskin.DoorReach"/>
    /// söyler, turun sonunda kimin öleceği Core'un kuralıdır.
    /// </summary>
    public static class RaidLastTurnText
    {
        /// <summary>
        /// Kaçışın son turu: tahtadaki her uzman bir satırda geçer (Ek5-V165). Önce yetişemeyenler (tek kalın satır), sonra yetişebilenler, kapı
        /// karesinde duranlar, yerde yatanlar ve yükü taşıyan köpek. <see cref="Baskin.DoorReach"/> boşsa (odasız tahta) herkes yetişebilen sayılır.
        /// </summary>
        public static RaidConfirmLine[] Escape(Baskin.BState B, Func<Baskin.Unit, string> name)
        {
            var reach = Baskin.DoorReach(B).ToDictionary(r => r.Unit, r => r.State);
            var team = B.Units.Where(u => Baskin.IsSpecialist(u) && Baskin.OnBoard(u))
                .Select(u => (Unit: u, State: reach.TryGetValue(u.Id, out var s) ? s : Baskin.DoorReachState.Reaches)).ToList();
            var lines = new List<RaidConfirmLine>();
            var late = team.Where(u => u.State == Baskin.DoorReachState.Cannot).Select(u => name(u.Unit)).ToList();
            if (late.Count > 0) lines.Add(new RaidConfirmLine { Strong = Loc.F("{0} yetişemez.", string.Join(Loc.T(", "), late)) });
            foreach (var state in new[] { Baskin.DoorReachState.Reaches, Baskin.DoorReachState.AtDoor })
                lines.AddRange(team.Where(u => u.State == state).Select(u => new RaidConfirmLine { Text = Loc.F("{0} geride kalırsa kalıcı olarak ölür.", name(u.Unit)) }));
            if (B.Room != null) lines.AddRange(B.Units.Where(FacilityMoveText.Lying).Select(u => new RaidConfirmLine
                { Text = FacilityMoveText.Stretcher(B) ? Loc.F("{0} yerde: biri ayakta çıkarsa sedyeyle çıkar.", name(u)) : Loc.F("{0} yerde: taşınmazsa ölür.", name(u)) }));
            if (B.Carrier != 0 && B.Units.Any(u => u.Id == B.Carrier && Baskin.IsDog(u) && Baskin.OnBoard(u))) lines.Add(new RaidConfirmLine { Text = Loc.T("Köpek yükle kalırsa yük kaybedilir") });
            return lines.ToArray();
        }

        /// <summary>Saldırıda kaçıştan önceki son tur (Ek5-S83 b): süre dolar, baskın kaybedilir.</summary>
        public static RaidConfirmLine[] Timeout() => new[] { new RaidConfirmLine { Text = Loc.T("Süre bu tur doluyor."), Strong = Loc.T("Baskın kaybedilir.") } };

        /// <summary>Savunmanın son turu: süre dolunca kanat tutulur.</summary>
        public static RaidConfirmLine[] Defense() => new[] { new RaidConfirmLine { Text = FacilityDefenseRaidText.LastTurnWarning } };
    }
}
