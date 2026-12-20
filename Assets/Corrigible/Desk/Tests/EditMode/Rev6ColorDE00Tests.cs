using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// CIEDE2000 (Rev6 · S23; <see cref="ColorDE00"/>): Sharma, Wu, Dalal (2005) Tablo 1'in 34 çifti (L1 a1 b1 | L2 a2 b2 → ΔE00, dört
    /// ondalık; tolerans 1e-4), simetri, kimlik ve sRGB'den proje regresyonu (Python referans uygulamasıyla hesaplandı).
    /// </summary>
    public class Rev6ColorDE00Tests
    {
        static readonly double[][] Sharma =
        {
            new double[] { 50, 2.6772, -79.7751, 50, 0, -82.7485, 2.0425 },
            new double[] { 50, 3.1571, -77.2803, 50, 0, -82.7485, 2.8615 },
            new double[] { 50, 2.8361, -74.0200, 50, 0, -82.7485, 3.4412 },
            new double[] { 50, -1.3802, -84.2814, 50, 0, -82.7485, 1.0000 },
            new double[] { 50, -1.1848, -84.8006, 50, 0, -82.7485, 1.0000 },
            new double[] { 50, -0.9009, -85.5211, 50, 0, -82.7485, 1.0000 },
            new double[] { 50, 0, 0, 50, -1, 2, 2.3669 },
            new double[] { 50, -1, 2, 50, 0, 0, 2.3669 },
            new double[] { 50, 2.49, -0.001, 50, -2.49, 0.0009, 7.1792 },
            new double[] { 50, 2.49, -0.001, 50, -2.49, 0.0010, 7.1792 },
            new double[] { 50, 2.49, -0.001, 50, -2.49, 0.0011, 7.2195 },
            new double[] { 50, 2.49, -0.001, 50, -2.49, 0.0012, 7.2195 },
            new double[] { 50, -0.001, 2.49, 50, 0.0009, -2.49, 4.8045 },
            new double[] { 50, -0.001, 2.49, 50, 0.0010, -2.49, 4.8045 },
            new double[] { 50, -0.001, 2.49, 50, 0.0011, -2.49, 4.7461 },
            new double[] { 50, 2.5, 0, 50, 0, -2.5, 4.3065 },
            new double[] { 50, 2.5, 0, 73, 25, -18, 27.1492 },
            new double[] { 50, 2.5, 0, 61, -5, 29, 22.8977 },
            new double[] { 50, 2.5, 0, 56, -27, -3, 31.9030 },
            new double[] { 50, 2.5, 0, 58, 24, 15, 19.4535 },
            new double[] { 50, 2.5, 0, 50, 3.1736, 0.5854, 1.0000 },
            new double[] { 50, 2.5, 0, 50, 3.2972, 0, 1.0000 },
            new double[] { 50, 2.5, 0, 50, 1.8634, 0.5757, 1.0000 },
            new double[] { 50, 2.5, 0, 50, 3.2592, 0.3350, 1.0000 },
            new double[] { 60.2574, -34.0099, 36.2677, 60.4626, -34.1751, 39.4387, 1.2644 },
            new double[] { 63.0109, -31.0961, -5.8663, 62.8187, -29.7946, -4.0864, 1.2630 },
            new double[] { 61.2901, 3.7196, -5.3901, 61.4292, 2.2480, -4.9620, 1.8731 },
            new double[] { 35.0831, -44.1164, 3.7933, 35.0232, -40.0716, 1.5901, 1.8645 },
            new double[] { 22.7233, 20.0904, -46.6940, 23.0331, 14.9730, -42.5619, 2.0373 },
            new double[] { 36.4612, 47.8580, 18.3852, 36.2715, 50.5065, 21.2231, 1.4146 },
            new double[] { 90.8027, -2.0831, 1.4410, 91.1528, -1.6435, 0.0447, 1.4441 },
            new double[] { 90.9257, -0.5406, -0.9208, 88.6381, -0.8985, -0.7239, 1.5381 },
            new double[] { 6.7747, -0.2908, -2.4247, 5.8714, -0.0985, -2.2286, 0.6377 },
            new double[] { 2.0776, 0.0795, -1.1350, 0.9033, -0.0636, -0.5514, 0.9082 },
        };

        [Test]
        public void Ciede2000_MatchesSharmaTable()
        {
            Assert.AreEqual(34, Sharma.Length, "Tablo 1'in 34 çifti");
            for (int i = 0; i < Sharma.Length; i++)
            {
                var v = Sharma[i];
                var p = new ColorDE00.Lab(v[0], v[1], v[2]);
                var q = new ColorDE00.Lab(v[3], v[4], v[5]);
                Assert.AreEqual(v[6], ColorDE00.DeltaE00(p, q), 1e-4, "çift " + (i + 1));
                Assert.AreEqual(v[6], ColorDE00.DeltaE00(q, p), 1e-4, "çift " + (i + 1) + " (ters)");
            }
        }

        [Test]
        public void Ciede2000_IsSymmetricAndZeroOnIdentity()
        {
            var hexes = new[] { "#1A4789", "#3D7BE0", "#9A1E14", "#B8241A", "#D2483F", "#854005", "#F5D646", "#7A44C8", "#CB57B5", "#13909A", "#B58A57", "#000000", "#FFFFFF", "#808080" };
            foreach (var a in hexes)
            {
                Assert.AreEqual(0, ColorDE00.DeltaE00(a, a), 1e-9, a);
                foreach (var b in hexes) Assert.AreEqual(ColorDE00.DeltaE00(a, b), ColorDE00.DeltaE00(b, a), 1e-9, a + " ~ " + b);
            }
        }

        /// <summary>sRGB'den: kit kapısının eski CIE76 regresyon çiftleri (6,501 ve 79,798) ve C-sart notlarının çiftleri.</summary>
        [Test]
        public void Ciede2000_ProjectRegressionFromSrgb()
        {
            Assert.AreEqual(2.848, ColorDE00.DeltaE00("#C9A77A", "#C9A36B"), 0.01);
            Assert.AreEqual(52.121, ColorDE00.DeltaE00("#9A1E14", "#24592E"), 0.01);
            Assert.AreEqual(6.501, ColorDE00.DeltaE76(ColorDE00.FromHex("#C9A77A"), ColorDE00.FromHex("#C9A36B")), 0.01, "CIE76 aynı Lab'dan");
            // C-sart: A ekip mavisine ≈ 19 (desenle ayrılır), B en yakın proje kırmızısına ≈ 29, C yürüme mavisine ≈ 26
            Assert.AreEqual(19.24, ColorDE00.DeltaE00("#7A44C8", "#1A4789"), 0.02);
            Assert.AreEqual(29.01, ColorDE00.DeltaE00("#CB57B5", "#D2483F"), 0.02);
            Assert.AreEqual(25.84, ColorDE00.DeltaE00("#13909A", "#3D7BE0"), 0.02);
        }

        /// <summary>Lab dönüşümü kit kapısının float dönüşümüyle (<see cref="RaidKitGate.Lab"/>) aynı.</summary>
        [Test]
        public void Lab_AgreesWithTheGatesFloatConversion()
        {
            foreach (var hex in new[] { "C9A77A", "2C4C8E", "13909A", "F5D646", "000000", "FFFFFF" })
            {
                var c = RaidKitGate.Hex(hex);
                var d = ColorDE00.FromColor(c);
                var f = RaidKitGate.Lab(c);
                Assert.AreEqual(f.x, d.L, 0.02, hex + " L*"); Assert.AreEqual(f.y, d.A, 0.02, hex + " a*"); Assert.AreEqual(f.z, d.B, 0.02, hex + " b*");
            }
            var lab = ColorDE00.FromColor(new Color32(128, 128, 128, 255));
            Assert.AreEqual(53.585, lab.L, 0.01);
            Assert.AreEqual(0, lab.A, 0.01); Assert.AreEqual(0, lab.B, 0.01);
        }
    }
}
