using System;
using System.Globalization;

namespace PsyCurio.Shop
{
    /// <summary>
    /// Euro amounts as shown to the user, German style like the shelf strips: "3,00 €",
    /// "1.234,50 €". Independent of the device culture. Rounds half away from zero to cents.
    /// </summary>
    public static class Money
    {
        private static readonly NumberFormatInfo German = new NumberFormatInfo
        {
            NumberDecimalSeparator = ",",
            NumberGroupSeparator = ".",
            NegativeSign = "-",
        };

        public static string Format(decimal amount) =>
            Math.Round(amount, 2, MidpointRounding.AwayFromZero).ToString("#,##0.00", German) + " €";

        /// <summary>ItemData prices are floats; converted to decimal first (7 significant digits).</summary>
        public static string Format(float amount) => Format((decimal)amount);
    }
}
