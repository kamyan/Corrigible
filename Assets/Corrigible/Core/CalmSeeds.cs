using System.Collections.Generic;

namespace Corrigible.Core
{
    /// <summary>
    /// Sakin tohumlar (Docs/ILK-SAATLER-PLANI.md, aşama 3): oyuncunun başlattığı yeni harekât tohumunu buradan alır
    /// (<c>GameController.NewGame</c>). Havuz önceden ölçülmüştür, oyunda arama yapılmaz. Ölçüt, ilk baskın ilk vardiyada verildiğinde:
    /// <list type="bullet">
    /// <item>ilk aday grubu V.005'te gelir (<see cref="FirstGroupDay"/>);</item>
    /// <item>kapıdan kasanın yanına yol en çok <see cref="MaxPath"/> adım;</item>
    /// <item>ilk turda en çok <see cref="MaxAimedStations"/> telsiz istasyonuna nişan alınır;</item>
    /// <item>yalnız yanan işareti izleyen oyuncu baskını kazanır, kimse düşmez, en çok bir istasyon yıkılır.</item>
    /// </list>
    /// Yalnız tohumu seçer: oda üreticisi, kayıtlar (tohum kayıtta yazılıdır), sonraki odalar ve tohumu verilen oyunlar
    /// (<see cref="Simulation.NewGame"/>) değişmez. Oda üretimi, baskın kuralları ya da denge değişirse <c>CalmSeedTests</c> kırılır:
    /// havuz oradaki <c>Generate</c> ile yeniden üretilir.
    /// </summary>
    public static class CalmSeeds
    {
        /// <summary>İlk aday grubunun geldiği kapanışın günü (V.005 = gün 4).</summary>
        public const int FirstGroupDay = 4;
        public const int MaxPath = 8, MaxAimedStations = 1;

        public static IReadOnlyList<uint> Pool => pool;

        /// <summary>Havuzdan bir tohum; <paramref name="roll"/> çağıranın rastgele sayısı. <paramref name="skip"/>'teki tohumlar atlanır
        /// (sıradaki alınır; hepsi atlanıyorsa ilk seçilen).</summary>
        public static uint Pick(uint roll, ICollection<uint> skip = null)
        {
            uint size = (uint)pool.Length, first = roll % size;
            if (skip != null)
                for (uint i = 0; i < size; i++)
                {
                    uint seed = pool[(first + i) % size];
                    if (!skip.Contains(seed)) return seed;
                }
            return pool[first];
        }

        static readonly uint[] pool =
        {
            500017, 500144, 500169, 500190, 500275, 500601, 500666, 500719,
            500752, 500796, 500979, 501086, 501155, 501226, 501760, 501798,
            501992, 502041, 502063, 502068, 502083, 502111, 502142, 502157,
            502165, 502322, 502389, 502469, 502473, 502542, 502575, 502689,
            502750, 502787, 502798, 502811, 502935, 502939, 502963, 502985,
            503050, 503110, 503448, 503498, 503591, 503608, 503633, 503676,
            503809, 503837, 503881, 504069, 504108, 504148, 504334, 504373,
            504427, 504466, 504484, 504509, 504519, 504565, 504616, 504645,
            504825, 504886, 504891, 504981, 505014, 505068, 505103, 505262,
            505322, 505369, 505478, 505500, 505721, 505757, 505783, 505918,
            505944, 506065, 506086, 506104, 506284, 506285, 506341, 506588,
            506665, 506668, 506780, 506793, 506814, 506998, 507029, 507056,
            507206, 507222, 507231, 507372, 507722, 507734, 507773, 507785,
            507934, 508004, 508095, 508096, 508113, 508152, 508199, 508212,
            508213, 508270, 508278, 508365, 508455, 508488, 508577, 508605,
            508630, 508652, 508689, 508730, 508808, 508900, 508979, 508995,
            509131, 509137, 509226, 509254, 509263, 509323, 509358, 509372,
            509385, 509393, 509433, 509435, 509452, 509486, 509492, 509535,
            509593, 509601, 509643, 509716, 509754, 509788, 509797, 509864,
            509866, 509971, 509972, 510049, 510103, 510244, 510283, 510319,
            510336, 510347, 510354, 510518, 510553, 510616, 510629, 510673,
            510705, 510729, 510761, 510773, 510790, 511110, 511169, 511171,
            511199, 511244, 511314, 511535, 511565, 511591, 511680, 511799,
            511840, 511878, 512387, 512415, 512443, 512551, 512652, 512691,
            512942, 512966, 512975, 512998, 513052, 513053, 513059, 513159,
            513289, 513360, 513484, 513495, 513510, 513645, 513755, 513800,
            513897, 514031, 514064, 514102, 514171, 514226, 514235, 514315,
            514331, 514332, 514344, 514382, 514393, 514409, 514414, 514452,
            514564, 514655, 514674, 514675, 514831, 514832, 514877, 514926,
            514942, 515108, 515146, 515192, 515406, 515434, 515481, 515498,
            515502, 515605, 515721, 515780, 515820, 515834, 515881, 515900,
            515979, 516050, 516075, 516240, 516251, 516387, 516659, 516690,
        };
    }
}
