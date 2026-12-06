using System;
using UnityEngine;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// CIEDE2000 renk farkı (Rev6 · S23: kit kapısı, renk kapısı ve kit testleri hep ΔE00). Saf matematik, double; kL = kC = kH = 1.
    /// Kaynak: Sharma, Wu, Dalal (2005), "The CIEDE2000 color-difference formula: implementation notes, supplementary test data,
    /// and mathematical observations" (Tablo 1'in 34 çifti Rev6ColorDE00Tests'te). sRGB → Lab dönüşümü <see cref="RaidKitGate.Lab"/> ile
    /// aynı matris ve beyaz noktayı (D65, 2°) kullanır, ama float'a indirmeden.
    /// </summary>
    public static class ColorDE00
    {
        /// <summary>CIE Lab (double).</summary>
        public readonly struct Lab
        {
            public readonly double L, A, B;
            public Lab(double l, double a, double b) { L = l; A = a; B = b; }
            public double Chroma => Math.Sqrt(A * A + B * B);
            public override string ToString() => $"L* {L:F2} a* {A:F2} b* {B:F2}";
        }

        /// <summary>sRGB bileşeni (0–1) → doğrusal.</summary>
        public static double ToLinear(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);

        /// <summary>Doğrusal bileşen → sRGB (0–1).</summary>
        public static double ToGamma(double c) => c <= 0.0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055;

        /// <summary>Doğrusal RGB → CIE Lab (D65, 2°).</summary>
        public static Lab FromLinear(double r, double g, double b)
        {
            double x = (0.4124564 * r + 0.3575761 * g + 0.1804375 * b) / 0.95047;
            double y = 0.2126729 * r + 0.7151522 * g + 0.0721750 * b;
            double z = (0.0193339 * r + 0.1191920 * g + 0.9503041 * b) / 1.08883;
            double fx = F(x), fy = F(y), fz = F(z);
            return new Lab(116 * fy - 16, 500 * (fx - fy), 200 * (fy - fz));
        }

        static double F(double t) => t > 216.0 / 24389 ? Math.Pow(t, 1.0 / 3) : (24389.0 / 27 * t + 16) / 116;

        /// <summary>sRGB renk → CIE Lab (double hassasiyetli; alfa yok sayılır).</summary>
        public static Lab FromColor(Color srgb) => FromLinear(ToLinear(srgb.r), ToLinear(srgb.g), ToLinear(srgb.b));

        /// <summary>"#RRGGBB" ya da "RRGGBB" → Lab. Geçersizse <see cref="ArgumentException"/>.</summary>
        public static Lab FromHex(string hex)
        {
            if (!TryParseHex(hex, out var c)) throw new ArgumentException("geçersiz hex: " + hex);
            return FromColor(c);
        }

        /// <summary>"#RRGGBB" / "RRGGBB" (isteğe bağlı "#RRGGBBAA") → sRGB renk.</summary>
        public static bool TryParseHex(string hex, out Color color)
        {
            color = Color.magenta;
            if (string.IsNullOrWhiteSpace(hex)) return false;
            string h = hex.Trim();
            if (!h.StartsWith("#")) h = "#" + h;
            return ColorUtility.TryParseHtmlString(h, out color);
        }

        /// <summary>Rengin büyük harfli "#RRGGBB" yazımı.</summary>
        public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        public static double DeltaE00(Color a, Color b) => DeltaE00(FromColor(a), FromColor(b));

        public static double DeltaE00(string hexA, string hexB) => DeltaE00(FromHex(hexA), FromHex(hexB));

        /// <summary>CIE76 (Lab Öklid uzaklığı): yalnız bilgi ve eski değerlerle karşılaştırma için.</summary>
        public static double DeltaE76(Lab p, Lab q)
        {
            double dl = p.L - q.L, da = p.A - q.A, db = p.B - q.B;
            return Math.Sqrt(dl * dl + da * da + db * db);
        }

        /// <summary>CIEDE2000 (kL = kC = kH = 1). Simetrik; ΔE00(x, x) = 0.</summary>
        public static double DeltaE00(Lab p, Lab q) => DeltaE00(p.L, p.A, p.B, q.L, q.A, q.B);

        public static double DeltaE00(double l1, double a1, double b1, double l2, double a2, double b2)
        {
            const double Pow25_7 = 6103515625.0; // 25^7
            double c1 = Math.Sqrt(a1 * a1 + b1 * b1), c2 = Math.Sqrt(a2 * a2 + b2 * b2);
            double cBar = (c1 + c2) / 2, cBar7 = Math.Pow(cBar, 7);
            double g = 0.5 * (1 - Math.Sqrt(cBar7 / (cBar7 + Pow25_7)));
            double a1p = (1 + g) * a1, a2p = (1 + g) * a2;
            double c1p = Math.Sqrt(a1p * a1p + b1 * b1), c2p = Math.Sqrt(a2p * a2p + b2 * b2);
            double h1p = Hue(a1p, b1), h2p = Hue(a2p, b2);

            double dLp = l2 - l1, dCp = c2p - c1p;
            double dhp;
            if (c1p * c2p == 0) dhp = 0;
            else
            {
                dhp = h2p - h1p;
                if (dhp > 180) dhp -= 360;
                else if (dhp < -180) dhp += 360;
            }
            double dHp = 2 * Math.Sqrt(c1p * c2p) * Math.Sin(Rad(dhp / 2));

            double lBarP = (l1 + l2) / 2, cBarP = (c1p + c2p) / 2;
            double hBarP;
            if (c1p * c2p == 0) hBarP = h1p + h2p;
            else if (Math.Abs(h1p - h2p) <= 180) hBarP = (h1p + h2p) / 2;
            else if (h1p + h2p < 360) hBarP = (h1p + h2p + 360) / 2;
            else hBarP = (h1p + h2p - 360) / 2;

            double t = 1 - 0.17 * Math.Cos(Rad(hBarP - 30)) + 0.24 * Math.Cos(Rad(2 * hBarP)) + 0.32 * Math.Cos(Rad(3 * hBarP + 6))
                       - 0.20 * Math.Cos(Rad(4 * hBarP - 63));
            double dTheta = 30 * Math.Exp(-Math.Pow((hBarP - 275) / 25, 2));
            double cBarP7 = Math.Pow(cBarP, 7);
            double rc = 2 * Math.Sqrt(cBarP7 / (cBarP7 + Pow25_7));
            double l50 = (lBarP - 50) * (lBarP - 50);
            double sl = 1 + 0.015 * l50 / Math.Sqrt(20 + l50);
            double sc = 1 + 0.045 * cBarP;
            double sh = 1 + 0.015 * cBarP * t;
            double rt = -Math.Sin(Rad(2 * dTheta)) * rc;

            double xl = dLp / sl, xc = dCp / sc, xh = dHp / sh;
            return Math.Sqrt(Math.Max(0, xl * xl + xc * xc + xh * xh + rt * xc * xh));
        }

        static double Hue(double ap, double b)
        {
            if (ap == 0 && b == 0) return 0;
            double h = Math.Atan2(b, ap) * 180 / Math.PI;
            return h < 0 ? h + 360 : h;
        }

        static double Rad(double deg) => deg * Math.PI / 180;
    }
}
