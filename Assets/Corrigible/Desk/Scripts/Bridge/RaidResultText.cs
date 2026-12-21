using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Sonuç kartının (<see cref="RaidResultCardView"/>) üst yazısı ve üç satırı, tek yerden (Ek5-E12b; metin_karari.md §3.2, §3.3): HEDEF (savunmada DALGA), İSTASYON ve
    /// kaçış başladıysa TAHLİYE, başlamadıysa ve savunmada EKİP. Damgayı veri kaynağı seçer.
    /// </summary>
    public static class RaidResultText
    {
        /// <summary>"BASKIN · V.014"; vardiyası olmayan örnek tahtada yalnız "BASKIN".</summary>
        public static string Head(int shift) => shift > 0 ? DeskText.Upper(Loc.F("Baskın · V.{0:000}", shift)) : DeskLoc.Instance.Ctx("result", "BASKIN");

        /// <param name="standing">Ayakta kalan telsiz istasyonu.</param>
        /// <param name="stations">Baskının başındaki istasyonlar.</param>
        public static RaidResultRow[] Rows(string target, int standing, int stations, RaidResultRow team) =>
            Rows(new RaidResultRow { Label = Loc.T("HEDEF"), Value = target }, standing, stations, team);

        public static RaidResultRow[] Rows(RaidResultRow first, int standing, int stations, RaidResultRow team) => new[]
        {
            first,
            new RaidResultRow { Label = Loc.T("İSTASYON"), Value = Loc.F("{0}/{1} ayakta", standing, stations) },
            team,
        };

        /// <summary>Saldırının hedefi: "İkmal kasası alındı", "Düğüm 3/4"; birden çok hedefte (örnek tahta) kırılanlar, "1/3 kırıldı".</summary>
        /// <param name="targets">Hedeflerin türü ve canı; kırılanın canı 0.</param>
        /// <param name="cargoLost">Kasa açıldı, yük çıkmadı.</param>
        public static string Target(IReadOnlyList<(string kind, int hp, int max)> targets, bool loot, bool won, bool cargoLost)
        {
            if (targets.Count == 0) return "—";
            if (targets.Count > 1) return Broken(Loc.F("{0}/{1}", targets.Count(t => t.hp <= 0), targets.Count));
            var (kind, hp, max) = targets[0];
            if (!loot)
            {
                string name = kind == "node" ? Loc.T("Düğüm") : Loc.T("Çekirdek");
                return hp > 0 ? Loc.F("{0} {1}", name, Loc.F("{0}/{1}", hp, max)) : Broken(name);
            }
            string crate = Loc.T("İkmal kasası");
            return hp > 0 ? Loc.F("{0} {1}", crate, Loc.T("geride kaldı")) : won ? Loc.F("{0} {1}", crate, Loc.T("alındı")) : cargoLost ? Loc.F("{0} {1}", crate, Loc.T("kayboldu")) : Broken(crate);
        }

        /// <summary>Savunmanın ilk satırı: gelen dalgalar, "DALGA 3/3".</summary>
        public static RaidResultRow Waves(int arrived, int total) => new RaidResultRow { Label = Loc.T("DALGA"), Value = Loc.F("{0}/{1}", arrived, total) };

        static string Broken(string what) => Loc.F("{0} {1}", what, Loc.T("kırıldı"));

        /// <summary>
        /// Ekip satırı: kaçış başladıysa TAHLİYE ve çıkanlar, değilse EKİP ve ayaktakiler. Ekler bu sırayla: çıkarılan düşenler, yalnız TAHLİYE'de
        /// yaralıların adları, Katar'da kenardan düşenler.
        /// </summary>
        public static RaidResultRow Team(bool escaped, int up, int team, int extracted = 0, IReadOnlyList<string> wounded = null, int overboard = 0)
        {
            string value = escaped ? extracted > 0 ? Loc.F("{0}/{1} · {2} çıkarıldı", up, team, extracted) : Loc.F("{0}/{1}", up, team)
                : extracted > 0 ? Loc.F("{0}/{1} ayakta · {2} çıkarıldı", up, team, extracted) : Loc.F("{0}/{1} ayakta", up, team);
            if (escaped && wounded != null && wounded.Count > 0) value = Loc.F("{0} · {1} yaralı", value, string.Join(", ", wounded));
            if (FacilityConditionText.ResultOverboard(overboard) is string fell) value = Loc.F("{0} {1}", value, fell);
            return new RaidResultRow { Label = escaped ? Loc.T("TAHLİYE") : Loc.T("EKİP"), Value = value };
        }

        /// <summary>
        /// Sığınağa yaralı dönecek uzmanların adları, kadro sırasıyla. Kural Core'un, sonuç yazılmadan önce: kartlı oyunda
        /// <c>Simulation.ReturnPlanningSquad</c> (yarım tayında eksik çıkılan can geri gelir), kartsızda <c>Simulation.ReturnSquad</c> (yedek
        /// yaralanmaz). Düşen ve taraf değiştiren yaralı değildir (canı 0); köpek ve tutsak kadroda yoktur.
        /// </summary>
        /// <param name="sim">Örnek tahtada null.</param>
        public static string[] Wounded(Simulation sim, RaidParams p, RaidResult result)
        {
            var squad = p?.Squad;
            if (squad == null) return Array.Empty<string>();
            bool Hurt(SquadSlot slot, int hp)
            {
                var person = sim?.Board?.Person(slot.PersonId);
                return hp > 0 && (person != null ? hp + Math.Max(0, person.Hp - slot.Hp) < person.MaxHp : !slot.Rookie && hp < Simulation.MaxHp(slot.Type));
            }
            return Enumerable.Range(0, Math.Min(squad.Count, result.Hp.Count)).Where(i => Hurt(squad[i], result.Hp[i])).Select(i => FacilityRaidText.PersonName(p, i)).ToArray();
        }
    }
}
