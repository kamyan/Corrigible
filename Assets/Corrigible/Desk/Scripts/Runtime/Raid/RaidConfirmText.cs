using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskının onay panellerinin başlığı ve satırları (Ek5-E10; metin_karari.md §5). Son turun satırlarını veri kaynağı yazar
    /// (<see cref="RaidViewModel.LastTurnLines"/>); öbürleri görünüm modelinin verisinden burada kurulur.
    /// </summary>
    public static class RaidConfirmText
    {
        /// <summary>Emrin onayı: son turda SON TUR, değilse hakkı duran birimler (Ek5-S28).</summary>
        public static string EndTitle(RaidViewModel vm) => vm.LastTurnLines.Length > 0 ? Loc.T("SON TUR") : Loc.T("HAKKI DURAN BİRİM");

        /// <summary>Emrin onayının satırları; onay istenmiyorsa null.</summary>
        public static RaidConfirmLine[] End(RaidViewModel vm) =>
            !vm.EndConfirm || vm.Finished ? null : vm.LastTurnLines.Length > 0 ? vm.LastTurnLines : vm.Unused.Select(u => new RaidConfirmLine { Text = Unused(u) }).ToArray();

        static string Unused(RaidUnusedModel u)
        {
            string rights = u.Move && u.Ability ? Loc.T("hareket + yetenek") : u.Move ? Loc.T("hareket") : Loc.T("yetenek");
            return u.ThreatOrder > 0 ? Loc.F("{0} · {1} kullanılmadı\n#{2} dron onu vuracak · −1", u.Name, rights, u.ThreatOrder) : Loc.F("{0} · {1} kullanılmadı", u.Name, rights);
        }

        /// <summary>Geri çekilmenin onayının satırı: savunmanın, tesisin, ikmalin ya da sabotajın metni; onay istenmiyorsa null.</summary>
        public static RaidConfirmLine[] Retreat(RaidViewModel vm) => !vm.RetreatArmed || vm.Finished ? null : new[]
        {
            new RaidConfirmLine { Text = !string.IsNullOrEmpty(vm.RetreatBody) ? vm.RetreatBody : RaidText.Get(vm.BlueprintWing > 0 ? "raid.retreat.bodyFacility" : vm.IsLootMission ? "raid.retreat.bodyLoot" : "raid.retreat.body") },
        };
    }
}
