using System.Globalization;
using WrapCal.Features.PlanWrap;

namespace WrapCal.UnitTests;

public class LengthFormatTests
{
    [Test]
    [Arguments("4 1/8", 4.125)]
    [Arguments("4-1/8", 4.125)]
    [Arguments("1 7/8", 1.875)]
    [Arguments("1/8", 0.125)]
    [Arguments("3/4", 0.75)]
    [Arguments("33/8", 4.125)]
    [Arguments("1.5", 1.5)]
    [Arguments("30", 30)]
    public async Task Parses_inches_written_as_fractions_or_decimals(string text, double expected)
    {
        using var culture = InvariantCulture();

        bool parsed = LengthFormat.TryParse(text, LengthUnit.Inches, out double value);

        await Assert.That(parsed).IsTrue();
        await Assert.That(value).IsEqualTo(expected);
    }

    [Test]
    [Arguments("0.075", 0.125)]
    [Arguments("1.9", 2.0)]
    [Arguments("1/3", 0.375)]
    [Arguments("1/16", 0.125)]
    public async Task Rounds_inch_input_up_to_the_next_eighth(string text, double expected)
    {
        using var culture = InvariantCulture();

        await Assert.That(LengthFormat.TryParse(text, LengthUnit.Inches, out double value)).IsTrue();
        await Assert.That(value).IsEqualTo(expected);
    }

    [Test]
    [Arguments("4.4", "4 1/2")]
    [Arguments("4.575", "4 5/8")]
    [Arguments("1.875", "1 7/8")]
    [Arguments("0.075", "1/8")]
    [Arguments("0.5", "1/2")]
    [Arguments("1.5", "1 1/2")]
    [Arguments("30", "30")]
    [Arguments("0", "0")]
    public async Task Formats_inches_as_mixed_fractions_rounded_up(string inches, string expected)
    {
        using var culture = InvariantCulture();

        string formatted = LengthFormat.Format(double.Parse(inches, CultureInfo.InvariantCulture), LengthUnit.Inches);

        await Assert.That(formatted).IsEqualTo(expected);
    }

    [Test]
    public async Task Leaves_a_value_already_on_the_grid_alone()
    {
        using var culture = InvariantCulture();

        // 1.875 * 8 is exactly 15, and float noise must not push it to the next eighth.
        await Assert.That(LengthFormat.Format(1.875, LengthUnit.Inches)).IsEqualTo("1 7/8");
        await Assert.That(LengthFormat.RoundUp(0.125, LengthUnit.Inches)).IsEqualTo(0.125);
    }

    [Test]
    public async Task Formats_and_parses_centimeters_as_decimals()
    {
        using var culture = InvariantCulture();

        await Assert.That(LengthFormat.Format(38.5, LengthUnit.Centimeters)).IsEqualTo("38.5");
        await Assert.That(LengthFormat.FormatInput(38.5, LengthUnit.Centimeters)).IsEqualTo("38.5");
        await Assert.That(LengthFormat.FormatInput(30, LengthUnit.Centimeters)).IsEqualTo("30");
        await Assert.That(LengthFormat.TryParse("38.5", LengthUnit.Centimeters, out double value)).IsTrue();
        await Assert.That(value).IsEqualTo(38.5);
    }

    [Test]
    [Arguments("22.86", 22.9)]
    [Arguments("0.3175", 0.4)]
    [Arguments("0.05", 0.1)]
    [Arguments("12", 12.0)]
    public async Task Rounds_centimeter_input_up_to_the_next_millimeter(string text, double expected)
    {
        using var culture = InvariantCulture();

        await Assert.That(LengthFormat.TryParse(text, LengthUnit.Centimeters, out double value)).IsTrue();
        await Assert.That(value).IsEqualTo(expected);
    }

    [Test]
    public async Task Leaves_a_centimeter_value_already_on_the_millimeter_grid_alone()
    {
        using var culture = InvariantCulture();

        // 0.3 * 10 is 3, and float noise must not push it to the next millimeter.
        await Assert.That(LengthFormat.Format(0.3, LengthUnit.Centimeters)).IsEqualTo("0.3");
        await Assert.That(LengthFormat.RoundUp(0.3, LengthUnit.Centimeters)).IsEqualTo(0.3);
        await Assert.That(LengthFormat.RoundUp(22.9, LengthUnit.Centimeters)).IsEqualTo(22.9);
    }

    [Test]
    [Arguments(0.3175, 0.3)]
    [Arguments(22.86, 22.9)]
    [Arguments(15.24, 15.2)]
    public async Task Rounds_converted_centimeters_to_the_nearest_millimeter(double cm, double expected)
    {
        await Assert.That(LengthFormat.RoundToNearest(cm, LengthUnit.Centimeters)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(0.03937, 0.125)]
    [Arguments(0.1181, 0.125)]
    [Arguments(0.125, 0.125)]
    [Arguments(3.937, 3.875)]
    public async Task Rounds_converted_inches_to_the_nearest_eighth(double inches, double expected)
    {
        await Assert.That(LengthFormat.RoundToNearest(inches, LengthUnit.Inches)).IsEqualTo(expected);
    }

    [Test]
    public async Task Rejects_text_that_is_not_a_number_or_fraction()
    {
        await Assert.That(LengthFormat.TryParse("abc", LengthUnit.Inches, out _)).IsFalse();
        await Assert.That(LengthFormat.TryParse("1/0", LengthUnit.Inches, out _)).IsFalse();
        await Assert.That(LengthFormat.TryParse("4 9/8", LengthUnit.Inches, out _)).IsFalse();
        await Assert.That(LengthFormat.TryParse("", LengthUnit.Inches, out _)).IsFalse();
    }

    [Test]
    public async Task Filters_a_length_field_to_the_characters_a_length_uses()
    {
        await Assert.That(LengthFormat.FilterInput("4 1/8")).IsEqualTo("4 1/8");
        await Assert.That(LengthFormat.FilterInput("4-1/8")).IsEqualTo("4-1/8");
        await Assert.That(LengthFormat.FilterInput("12.5")).IsEqualTo("12.5");
        await Assert.That(LengthFormat.FilterInput("9`")).IsEqualTo("9");
        await Assert.That(LengthFormat.FilterInput("4` 1/8")).IsEqualTo("4 1/8");
        await Assert.That(LengthFormat.FilterInput("a1b2")).IsEqualTo("12");
        await Assert.That(LengthFormat.FilterInput("`")).IsEqualTo("");
        await Assert.That(LengthFormat.FilterInput(null)).IsEqualTo("");
    }

    private static IDisposable InvariantCulture()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        return new RestoreCulture(previous);
    }

    private sealed class RestoreCulture(CultureInfo previous) : IDisposable
    {
        public void Dispose() => CultureInfo.CurrentCulture = previous;
    }
}
