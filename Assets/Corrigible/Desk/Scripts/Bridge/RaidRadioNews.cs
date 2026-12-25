using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Ekibin tek satırı (SonSalter_TelsizKonusmalari §6): oyuncunun hamlesinin ya da makine evresinin efektlerinden en önemli haber. Yalnız okur.
    /// Konuşan: hamleyi yapan, vurulan ya da yükü alan; öbür haberlerde olaya en yakın ayakta kişi. Konuşacak kimse yoksa ve baskın bittiyse
    /// satır yoktur.
    /// </summary>
    public static class RaidRadioNews
    {
        /// <param name="fx">Hamlenin ya da evrenin efektleri (yürüyüşte boş liste: DoMove <c>FxList</c>'i temizlemez).</param>
        /// <param name="before">Hamleden ya da evreden önceki tahtanın kopyası.</param>
        /// <param name="actor">Hamleyi yapan birim; makine evresinde 0.</param>
        public static RadioLine Of(IReadOnlyList<Baskin.Fx> fx, Baskin.BState before, Baskin.BState after, int actor)
        {
            if (fx == null || before == null || after == null || after.Phase == "won" || after.Phase == "lost") return null;
            // Evrede doğan makine öncesinde yoktur
            Baskin.Unit Unit(int id) => before.Units.FirstOrDefault(u => u.Id == id) ?? after.Units.FirstOrDefault(u => u.Id == id);
            bool Person(Baskin.Fx f) => f.Unit > 0 && Baskin.IsSpecialist(Unit(f.Unit));
            bool Machine(Baskin.Fx f) => f.Unit > 0 && Unit(f.Unit)?.Side == 'e';
            // Kırılan ve hasar alan nesne efekte adıyla yazılır (Core: break, dmg); eskilerde karenin nesnesi
            string Thing(Baskin.Fx f) => f.Unit > 0 ? null : f.Obj ?? (Inside(before, f.X, f.Y) ? before.Cells[f.Y, f.X].O?.K : null);
            bool Down(Baskin.Fx f) => f.K == "die" || f.K == "fall";
            string Name(int id) => Called(Unit(id));
            string Speaker(Baskin.Unit u) => u == null ? null : RaidRadioText.Speaker(u);
            Baskin.Unit Standing(int id) => after.Units.FirstOrDefault(u => u.Id == id && Baskin.IsSpecialist(u) && Baskin.OnBoard(u));
            string Near(int x, int y, int not = 0) => Speaker(after.Units.Where(u => Baskin.IsSpecialist(u) && Baskin.OnBoard(u) && u.Id != not)
                .OrderBy(u => Math.Abs(u.X - x) + Math.Abs(u.Y - y)).ThenBy(u => u.Id).FirstOrDefault());
            // Hamleyi yapan tahtadan ayrıldıysa (ya da uzman değilse: köpek) haberi en yakındaki verir
            string Actor(Baskin.Fx f) => Standing(actor) is Baskin.Unit a ? Speaker(a) : Near(f.X, f.Y);
            string Self(Baskin.Fx f) => Standing(f.Unit) is Baskin.Unit u ? Speaker(u) : Near(f.X, f.Y);
            if (Near(0, 0) == null) return null;

            var fell = fx.FirstOrDefault(f => Down(f) && Person(f));
            if (fell != null) return RaidRadioText.Fell(Near(fell.X, fell.Y, fell.Unit), Name(fell.Unit));
            var station = fx.FirstOrDefault(f => f.K == "break" && Thing(f) == Baskin.StationKind);
            if (station != null) return RaidRadioText.StationLost(Near(station.X, station.Y), Baskin.Stations(after).Count);
            var drop = fx.FirstOrDefault(f => f.K == "cargo-drop");
            if (drop != null) return RaidRadioText.CargoDropped(Near(drop.X, drop.Y));
            var target = fx.FirstOrDefault(f => f.K == "break" && Thing(f) is string k && Baskin.IsTarget(k));
            if (target != null) return RaidRadioText.TargetDown(Actor(target), after.Escape);
            // Yürüyüşle alınan kasa da haberdir (düz yürüyüşün tek istisnası); köpek taşırsa en yakın kişi söyler
            if (before.Carrier == 0 && after.Carrier != 0 && Unit(after.Carrier) is Baskin.Unit carrier)
                return RaidRadioText.CargoTaken(Standing(carrier.Id) is Baskin.Unit c ? Speaker(c) : Near(carrier.X, carrier.Y));
            var downs = fx.Where(f => Down(f) && Machine(f)).ToList();
            if (downs.Count > 0) return RaidRadioText.MachineDown(Actor(downs[0]), Name(downs[0].Unit), downs.Select(f => f.Unit).Distinct().Count());
            var locked = fx.FirstOrDefault(f => f.K == "lock" && Person(f));
            if (locked != null) return RaidRadioText.Locked(Self(locked));
            var hurt = fx.Where(f => f.K == "dmg" && Person(f)).Select(f => after.Units.FirstOrDefault(u => u.Id == f.Unit))
                .Where(u => u != null && Baskin.OnBoard(u)).OrderBy(u => u.Hp).ThenBy(u => u.Id).FirstOrDefault();
            if (hurt != null) return RaidRadioText.Hurt(Speaker(hurt), hurt.Hp);
            var plate = fx.FirstOrDefault(f => f.K == "plate" && Person(f));
            if (plate != null) return RaidRadioText.PlateHeld(Self(plate));
            var struck = fx.FirstOrDefault(f => f.K == "dmg" && Thing(f) == Baskin.StationKind);
            if (struck != null) return RaidRadioText.StationHurt(Near(struck.X, struck.Y));
            if (actor == 0)
            {
                // Köpek ya da aygıt vurulduysa "hasar yok" denmez (o da ekip): susar
                if (fx.Any(f => f.Unit > 0 && Unit(f.Unit) is Baskin.Unit p && p.Side == 'p' && !Baskin.IsSpecialist(p) && (f.K == "dmg" || Down(f) || f.K == "plate" || f.K == "lock")))
                    return null;
                return RaidRadioText.Quiet(Near(Baskin.N / 2, Baskin.N / 2), !after.Units.Any(u => Baskin.IsSpecialist(u) && u.Dead));
            }
            var hit = fx.FirstOrDefault(f => f.K == "dmg" && Machine(f));
            if (hit != null) return RaidRadioText.MachineHurt(Actor(hit));
            var armor = fx.FirstOrDefault(f => f.K == "armor");
            return armor != null ? RaidRadioText.Armored(Actor(armor)) : null;
        }

        /// <summary>Cümlenin içindeki ad: kişinin adı, yoksa türün çevrilmiş adı (“Bakım robotu”).</summary>
        public static string Called(Baskin.Unit u) =>
            u == null ? string.Empty : !string.IsNullOrEmpty(u.PersonName) ? u.PersonName : Loc.T(Baskin.UnitTypes[u.Type].Name);

        static bool Inside(Baskin.BState B, int x, int y) => x >= 0 && y >= 0 && y < B.Cells.GetLength(0) && x < B.Cells.GetLength(1);
    }
}
