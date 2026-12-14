using System;
using System.Globalization;

namespace Primordia.Core
{
    /// <summary>
    /// Formatea magnitudes incrementales basadas en double (K, M, B, T, Qa, Qi, Sx, Sp, Oc, No, Dc).
    /// </summary>
    public static class NumberFormatter
    {
        private static readonly string[] Suffixes =
        {
            "", "K", "M", "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No", "Dc"
        };

        public static string Format(double value, int decimals = 1)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                return "0";

            if (value < 0)
                return "-" + Format(-value, decimals);

            if (value < 1000.0)
            {
                if (value < 10.0 && Math.Abs(value - Math.Round(value)) > 0.05)
                    return value.ToString("0.0", CultureInfo.InvariantCulture);
                return Math.Floor(value).ToString("0", CultureInfo.InvariantCulture);
            }

            int tier = (int)Math.Floor(Math.Log10(value) / 3.0);
            if (tier < Suffixes.Length)
            {
                double scaled = value / Math.Pow(1000.0, tier);
                string fmt = decimals == 2 ? "0.00" : "0.0";
                return scaled.ToString(fmt, CultureInfo.InvariantCulture) + " " + Suffixes[tier];
            }

            return value.ToString("0.00e+0", CultureInfo.InvariantCulture);
        }

        public static string FormatRate(double perSecond)
        {
            string formatted = perSecond < 10.0
                ? perSecond.ToString("0.0", CultureInfo.InvariantCulture)
                : Format(perSecond);
            string unit = LocalizationManager.GetOrFallback("common.per_sec_unit", "/ s");
            return "+" + formatted + " " + unit;
        }
    }
}
