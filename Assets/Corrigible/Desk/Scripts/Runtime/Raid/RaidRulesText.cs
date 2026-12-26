using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk
{
    /// <summary>
    /// KURALLAR kartının metinleri (Ek5-E12c): göreve ve kadroya göre altı satır, lejantın adları. Temel cümleler <see cref="RaidText"/>'te
    /// (<c>rules.*</c>, <c>legend.*</c>), savunmanın bölümü veri kaynağından (<see cref="RaidViewModel.RulesDefense"/>).
    /// </summary>
    public static class RaidRulesText
    {
        static bool Defense(RaidViewModel vm) => !string.IsNullOrEmpty(vm.RulesDefense);

        /// <summary>Kartın satırları, yukarıdan aşağı: ok, seçim, zırh ya da kasa, itme, siviller, kazanma. null: o görevde yeri olmayan satır.</summary>
        public static string[] Lines(RaidViewModel vm)
        {
            bool facility = vm.BlueprintWing > 0;
            string pick = RaidText.Get("rules.2");
            if (Has(vm, 'M')) pick += "\n" + Loc.T("Madenci: dinamit bitişik duvarı yıkar (baskında sınırlı); moloz bir kare öteye 1 hasar. Açılan delik makinelerin atış hattını da açar.");
            if (Has(vm, 'S')) pick += "\n" + Loc.T("Sis: bu turun makine evresinde atış ve kilit sise girince kaybolur; bakım robotu ve havan sisli kareye vuramaz. Patlamayı kesmez.");
            if (facility) pick += "\n" + Loc.T("Tesis hamleleri: pusu, koşu darbesi, taşıma, fırlatma, iki kişilik iş, menfez. Kartta satıra tıklamak o hamleyi kurar; pusu, taşıma ve bırakma hemen olur.");
            // Savunmada hedef dolap yok, ayakta kalan istasyon da güven kazandırmaz
            string armour = vm.IsLootMission ? Loc.T("Her uzman bitişik kasayı açar; açan malzemeyi taşır ve atabilir. Kasa zırhlıdır: darbe ona işlemez.")
                : Defense(vm) ? null : RaidText.Get("rules.3");
            string win = Defense(vm) ? vm.RulesDefense
                : vm.IsLootMission ? Loc.T("İkmal görevi: kasayı herhangi bir uzmanla aç, sonra bütün ekip giriş karelerinden çıksın; malzeme taşıyan çıkınca alınır. Tur sınırı yok; bütün uzmanlar düşerse ya da ekip malzemesiz çıkarsa görev kaybedilir.")
                : RaidText.Get("rules.6");
            if (facility && !Defense(vm)) win += "\n" + (vm.Stretcher ? Loc.T("Düşen tahtada kalır: ekipten biri ayakta çıkarsa sedyeyle çıkarılır, yoksa ölür. Yükü taşıyan düşerse yük yere düşer; kareye giren ilk ekip üyesi alır.")
                : Loc.T("Düşen tahtada kalır: yanındaki uzman sırtlayıp giriş kapısından çıkarmazsa ölür. Taşıyan yalnız yürür, normalden yavaş. Yükü taşıyan düşerse yük yere düşer; kareye giren ilk ekip üyesi alır."));
            return new[] { RaidText.Get("rules.1"), pick, armour, RaidText.Get("rules.4"), RaidText.Get(Defense(vm) ? "rules.5.defense" : "rules.5"), win };
        }

        /// <summary>Lejantın adları, <see cref="RaidRulesCardView"/>'daki işaretlerin sırasıyla.</summary>
        public static string[] Legend(RaidViewModel vm) => new[]
        {
            RaidText.Get("legend.move"), RaidText.Get("legend.target"), RaidText.Get("legend.hit"), RaidText.Get(Defense(vm) ? "legend.arrival" : "legend.wake"),
            RaidText.Get("legend.order"), RaidText.Get("legend.armor"), Channel(vm),
            RaidText.Get("legend.attack"), RaidText.Get("legend.repair"), RaidText.Get("legend.shield"), RaidText.Get("legend.copy"),
        };

        /// <summary>Kanalın binadaki adı (bina kiti, BASKIN-MEKANLARI Katman 6): "Elektrikli kanal · bara kanalı"; kit yoksa yalnız kendisi.</summary>
        static string Channel(RaidViewModel vm) => string.IsNullOrEmpty(vm.CableName) ? RaidText.Get("legend.channel")
            : Loc.F("{0} · <nobr>{1}</nobr>", RaidText.Get("legend.channel"), DeskText.Lower(vm.CableName, DeskFormat.Lang));

        /// <summary>Lejantta uyanacak robotun yerinde savunmanın gelecek makinesi mi var.</summary>
        public static bool ShowsArrival(RaidViewModel vm) => Defense(vm);

        static bool Has(RaidViewModel vm, char letter) => vm.Team != null && vm.Team.Any(t => t.Letter == letter);
    }
}
