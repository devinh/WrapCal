using System.Globalization;

namespace WrapCal.Features.PlanWrap;

/// <summary>
/// Reads and writes lengths the way the form and the plan show them: millimeters in centimeters,
/// and fractions down to 1/8 in inches. Typed and reported lengths round up to the next mark
/// their unit can show, so a cut is never smaller than it needs to be; a unit conversion rounds
/// to the nearest mark instead, so switching does not make the size grow.
/// </summary>
internal static class LengthFormat
{
    private const int EighthsPerInch = 8;
    private const int MillimetersPerCentimeter = 10;

    /// <summary>Rounds a length in the given unit up to the next 1/8 in or 1 mm.</summary>
    public static double RoundUp(double value, LengthUnit unit) =>
        unit == LengthUnit.Inches
            ? CeilingToStep(value, EighthsPerInch) / EighthsPerInch
            : CeilingToStep(value, MillimetersPerCentimeter) / MillimetersPerCentimeter;

    /// <summary>
    /// Rounds a length to the nearest mark its unit can show — 1/8 in or 1 mm — and never to
    /// zero for a positive length. Switching units uses this: rounding up made the same size
    /// grow a step on every switch, while the nearest mark keeps an inch value intact through a
    /// round trip and settles a centimeter value instead of creeping.
    /// </summary>
    public static double RoundToNearest(double value, LengthUnit unit)
    {
        int stepsPerUnit = unit == LengthUnit.Inches ? EighthsPerInch : MillimetersPerCentimeter;
        double steps = Math.Round(value * stepsPerUnit, MidpointRounding.AwayFromZero);

        if (value > 0 && steps < 1)
        {
            steps = 1;
        }
        else if (value < 0 && steps > -1)
        {
            steps = -1;
        }

        return steps / stepsPerUnit;
    }

    /// <summary>
    /// Rounds a centimeter length up to the next mark of the output unit. Rounding the sheet
    /// itself — not only its label — is what keeps the strips, the positions and the roll length
    /// adding up to the values the reader is shown.
    /// </summary>
    public static double RoundUpCm(double centimeters, LengthUnit unit) =>
        UnitConverter.ToCm(RoundUp(UnitConverter.FromCm(centimeters, unit), unit), unit);

    /// <summary>A length as the plan reports it: one decimal in cm, a mixed fraction in inches.</summary>
    public static string Format(double value, LengthUnit unit) =>
        unit == LengthUnit.Inches
            ? FormatInches(value)
            : RoundUp(value, unit).ToString("F1", CultureInfo.CurrentCulture);

    /// <summary>A length as an input field shows it: a fraction in inches, millimeters in cm.</summary>
    public static string FormatInput(double value, LengthUnit unit) =>
        unit == LengthUnit.Inches
            ? FormatInches(value)
            : RoundUp(value, unit).ToString("0.#", CultureInfo.CurrentCulture);

    /// <summary>
    /// Keeps only the characters a length field can be written with: digits, a decimal point, a
    /// fraction slash, the hyphen of "4-1/8", and the space between a whole part and its
    /// fraction. Applied as the reader types, so a stray character never lands in the field at
    /// all rather than being reported after the fact.
    /// </summary>
    public static string FilterInput(string? text) =>
        string.IsNullOrEmpty(text) ? string.Empty : string.Concat(text.Where(IsLengthCharacter));

    private static bool IsLengthCharacter(char character) =>
        char.IsAsciiDigit(character) || character is '.' or '/' or ' ' or '-';

    /// <summary>
    /// Parses what a length field may hold: a decimal in either unit, and in inches also a
    /// fraction ("1/8", "4 1/8", "4-1/8") or an improper fraction ("33/8"). Values are rounded
    /// up to the next mark of their unit — 1/8 in or 1 mm.
    /// </summary>
    public static bool TryParse(string? text, LengthUnit unit, out double value)
    {
        value = 0;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string trimmed = text.Trim();

        if (unit == LengthUnit.Centimeters)
        {
            if (!double.TryParse(
                    trimmed, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
            {
                return false;
            }

            value = RoundUp(value, unit);
            return true;
        }

        if (!TryParseInches(trimmed, out double inches))
        {
            return false;
        }

        value = RoundUp(inches, unit);
        return true;
    }

    private static bool TryParseInches(string text, out double inches)
    {
        inches = 0;

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out inches))
        {
            return true;
        }

        string s = text;
        double sign = 1;

        if (s.StartsWith('-'))
        {
            sign = -1;
            s = s[1..].Trim();
        }
        else if (s.StartsWith('+'))
        {
            s = s[1..].Trim();
        }

        int slash = s.IndexOf('/');

        if (slash < 0)
        {
            return false;
        }

        string before = s[..slash].Trim();
        string after = s[(slash + 1)..].Trim();

        if (!int.TryParse(after, NumberStyles.None, CultureInfo.InvariantCulture, out int denominator)
            || denominator <= 0)
        {
            return false;
        }

        // "4 1/8" or "4-1/8" is a mixed number; "1/8" and "33/8" have no whole part.
        double whole = 0;
        string numeratorText = before;
        int split = before.LastIndexOfAny([' ', '-']);

        if (split >= 0)
        {
            string wholeText = before[..split].Trim();
            numeratorText = before[(split + 1)..].Trim();

            if (!int.TryParse(
                    wholeText, NumberStyles.None, CultureInfo.InvariantCulture, out int wholePart)
                || wholePart < 0)
            {
                return false;
            }

            whole = wholePart;
        }

        if (!int.TryParse(
                numeratorText, NumberStyles.None, CultureInfo.InvariantCulture, out int numerator)
            || numerator < 0)
        {
            return false;
        }

        if (split >= 0 && numerator >= denominator)
        {
            return false;
        }

        inches = sign * (whole + ((double)numerator / denominator));
        return true;
    }

    /// <summary>
    /// Rounds up to the next whole step of 1/<paramref name="stepsPerUnit"/> of a unit, and
    /// returns the step count. The tolerance keeps a value already on the grid — including one
    /// that came back through a conversion — from being pushed a whole step higher by float noise.
    /// </summary>
    private static double CeilingToStep(double value, int stepsPerUnit)
    {
        if (value == 0)
        {
            return 0;
        }

        double sign = value < 0 ? -1 : 1;
        double magnitude = Math.Abs(value) * stepsPerUnit;

        return sign * Math.Ceiling(magnitude - 1e-9);
    }

    private static string FormatInches(double inches)
    {
        int totalEighths = (int)Math.Round(CeilingToStep(inches, EighthsPerInch));
        string sign = totalEighths < 0 ? "-" : string.Empty;
        int magnitude = Math.Abs(totalEighths);
        int whole = magnitude / EighthsPerInch;
        int remainder = magnitude % EighthsPerInch;

        if (remainder == 0)
        {
            return sign + whole.ToString(CultureInfo.CurrentCulture);
        }

        int divisor = GreatestCommonDivisor(remainder, EighthsPerInch);
        string fraction = $"{remainder / divisor}/{EighthsPerInch / divisor}";

        return whole == 0
            ? sign + fraction
            : $"{sign}{whole.ToString(CultureInfo.CurrentCulture)} {fraction}";
    }

    private static int GreatestCommonDivisor(int a, int b)
    {
        while (b != 0)
        {
            (a, b) = (b, a % b);
        }

        return a;
    }
}
