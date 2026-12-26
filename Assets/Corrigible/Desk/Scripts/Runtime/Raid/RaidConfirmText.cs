using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskının onay panellerinin başlığı ve satırları (Ek5-E10; metin_karari.md §5), görünüm modelinin verisinden.
    /// </summary>
    public static class RaidConfirmText
    {
        /// <summary>Emrin onayı: hakkı duran birimler (Ek5-S28).</summary>
        public static string EndTitle => Loc.T("HAKKI DURAN BİRİM");

        /// <summary>Emrin onayının satırları; onay istenmiyorsa null.</summary>
        public static RaidConfirmLine[] End(RaidViewModel vm) =>
            !vm.EndConfirm || vm.Finished ? null : vm.LeaveConfirm ? vm.LeftBehind.Select(name => new RaidConfirmLine { Text = Loc.F("{0} yerde yatıyor\ngeride kalırsa ölür", name) }).ToArray() : vm.Unused.Select(u => new RaidConfirmLine { Text = Unused(u) }).ToArray();

        /// <summary>Son kişi çıkarken yerde yatan varsa (ilk saatler planı, aşama 2) aynı panel Çık'ı onaylatır.</summary>
        public static string TitleOf(RaidViewModel vm) => vm.LeaveConfirm ? Loc.T("YERDE KALAN VAR") : EndTitle;
        public static string ActionOf(RaidViewModel vm) => vm.LeaveConfirm ? Loc.T("YİNE DE ÇIK") : Loc.T("EMRİ İLET");

        static string Unused(RaidUnusedModel u)
        {
            // 22 Aralık 2026: kapıda duran ama çıkmayan (Çık satırı kullanılmadı)
            if (u.Gate) return u.ThreatOrder > 0 ? Loc.F("{0} · kapıda, çıkmadı\n#{1} dron onu vuracak · −1", u.Name, u.ThreatOrder) : Loc.F("{0} · kapıda, çıkmadı", u.Name);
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
