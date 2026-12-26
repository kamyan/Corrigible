using System.Linq;
using System.Text;
using Corrigible.Core;
using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>Duvardaki iki gösterge (SonSalter_IlkSaatler PROMPT §8).</summary>
    public enum Gauge { Alarm, Exposure }

    /// <summary>Göstergenin ne zaman örtülü olduğu (saf; yalnız okur). Yan dosyada −1: alan yok (eski dosya), 0 örtülü, 1 açık.</summary>
    public static class GaugeCovers
    {
        /// <summary>Örtü yalnız kartlı oyunda vardır.</summary>
        public static bool Used(Simulation sim) => sim?.Board != null;

        /// <summary>Göstergenin gösterecek değeri var: örtü inmeli.</summary>
        public static bool Due(Simulation sim, Gauge g) => g == Gauge.Exposure
            ? sim.Shelter != null && sim.Shelter.Exposure > 0
            : System.Math.Floor(sim.S.Alarm) >= 1 || Attacked(sim);

        static bool Attacked(Simulation sim) => sim.S.Counterattacks > 0 || sim.Facility != null && sim.Facility.Sieges.Count > 0;

        /// <summary>Kayıttan devamda açık başlar: yan dosya öyle diyorsa, değeri zaten görünüyorsa, alanı taşımayan eski dosyada da geçmişinden.</summary>
        public static bool StartsOpen(Simulation sim, Gauge g, int stored)
        {
            if (!Used(sim) || stored == 1 || Due(sim, g)) return true;
            return stored < 0 && (g == Gauge.Exposure
                ? sim.ShelterEvents != null && sim.ShelterEvents.Log.Any(l => l.Kind == "ifsa")
                : sim.S.RaidLog.Any(l => !l.Success));
        }
    }

    /// <summary>
    /// Göstergenin bilgi kâğıdı (SonSalter_IlkSaatler PROMPT §8): eşiğin tek cümlesi, altında sayıyı değiştirenler. Sayılar Balance'tan; sayı kalın ve sağa dayalı 44 px'lik
    /// sütunda (artan kırmızı, azalan yeşil), yazısı 12 px sonra. Odanın <see cref="HoverTag"/>'ında tek zengin metin.
    /// </summary>
    public static class GaugeNote
    {
        const float Column = 44, Gap = 12, Row = 22, After = 4;
        /// <summary>CP-Bold SDF eş aralıklıdır: bir harfin 18 puntodaki eni.</summary>
        const float Digit = 18 * 53.97f / 90;

        public static string Title(Gauge g) => g == Gauge.Alarm ? Loc.T("YZ ALARMI") : Loc.T("İFŞA");

        public static string Text(Simulation sim, Gauge g) => g == Gauge.Alarm ? Alarm(sim) : Exposure(sim);

        static string Alarm(Simulation sim)
        {
            var b = Begin(Loc.F("{0} olunca YZ karşı saldırır.", DeskFormat.Number(sim.B.liberationAlarmThreshold, 0)));
            Add(b, sim.AlarmPerShift, Loc.T("her vardiya"));
            Add(b, sim.B.liberationAlarmPerFailure, Loc.T("kaybedilen baskın"));
            if (sim.ShelterEvents != null) Add(b, -sim.B.blackoutAlarm, Loc.T("karartma"));
            return b.ToString();
        }

        static string Exposure(Simulation sim)
        {
            var b = Begin(Loc.F("{0} olunca YZ sığınağı bulur.", sim.B.exposureThreshold));
            Add(b, sim.B.exposureIgnoredTrace, Loc.T("görmezden gelinen iz"));
            Add(b, sim.B.exposureSabotage, Loc.T("sabotaj"));
            Add(b, sim.B.exposureInterrogation, Loc.T("sorgu"));
            if (sim.ExposureAlarmBonus > 0) b.Append('\n').Append(Loc.F("YZ ALARMI hızlandı ({0}).", Signed(sim.ExposureAlarmBonus)));
            return b.ToString();
        }

        static StringBuilder Begin(string sentence) =>
            new StringBuilder("<color=#").Append(ColorUtility.ToHtmlStringRGB(SiginakTheme.Active.ColorOf("gaugeNote.sentence"))).Append('>').Append(sentence).Append("</color><line-height=").Append(Px(Row + After)).Append('>');

        static void Add(StringBuilder b, double v, string word)
        {
            if (v == 0) return;
            string n = Signed(v), ink = "#" + ColorUtility.ToHtmlStringRGB(SiginakTheme.Active.ColorOf(v > 0 ? "gaugeNote.rise" : "gaugeNote.fall"));
            b.Append("\n<line-height=").Append(Px(Row)).Append("><pos=").Append(Px(Mathf.Max(0, Column - Digit * n.Length))).Append("><font=\"CP-Bold SDF\"><color=").Append(ink).Append('>')
                .Append(n).Append("</color></font><pos=").Append(Px(Column + Gap)).Append('>').Append(word);
        }

        static string Signed(double v) => DeskFormat.Signed(v, v == System.Math.Floor(v) ? 0 : 1);
        static string Px(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "px";
    }
}
