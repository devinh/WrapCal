namespace WrapCal.Features.PlanWrap;

/// <summary>
/// What the form binds to. Kept separate from <see cref="WrapOptions"/> so the domain records
/// carry no display concerns — the limits below describe what a person may type, not what the
/// planner accepts.
/// </summary>
public sealed class PlanWrapInput
{
    public const double MinRollWidth = 1.0;

    public const double MaxRollWidth = 1000.0;

    public const double MinOverlap = 0.0;

    public const double MaxOverlap = 100.0;

    public const double MinDimension = 0.1;

    public const double MaxDimension = 1000.0;

    public const int MaxNameLength = 50;

    /// <summary>
    /// As many rows as anyone could want to wrap in a sitting, and the point past which the
    /// page stops growing. The planner is quadratic in the number of boxes and runs on the
    /// browser's thread, so an uncapped list is a way to freeze the page that is showing it.
    /// </summary>
    public const int MaxBoxCount = 100;

    private const double DefaultRollWidth = 30;
    private const double DefaultOverlapMargin = 0.5;

    public double RollWidth { get; set; } = DefaultRollWidth;

    /// <summary>
    /// What the roll width field shows. The field binds to this rather than to the double so
    /// inches can be typed as fractions; the page parses it back into <see cref="RollWidth"/>.
    /// </summary>
    public string RollWidthText { get; set; } =
        LengthFormat.FormatInput(DefaultRollWidth, LengthUnit.Inches);

    public double OverlapMargin { get; set; } = DefaultOverlapMargin;

    /// <summary>What the overlap margin field shows; see <see cref="RollWidthText"/>.</summary>
    public string OverlapMarginText { get; set; } =
        LengthFormat.FormatInput(DefaultOverlapMargin, LengthUnit.Inches);

    public LengthUnit InputUnit { get; set; } = LengthUnit.Inches;

    public List<BoxInput> Boxes { get; set; } = [new()];

    /// <summary>
    /// Results are reported in the same unit the user typed in. There is deliberately no
    /// separate output-unit field: choosing imperial and being handed centimeters is
    /// surprising, and the form never exposed the control to change it.
    /// </summary>
    public WrapOptions ToOptions() =>
        new(RollWidth, OverlapMargin, InputUnit, InputUnit);

    /// <summary>
    /// Box dimensions themselves are checked by <see cref="PlanWrapLogic"/>, which reports
    /// failures as a <c>Result</c> — that also covers rules needing the roll width, which no
    /// single field can know.
    /// </summary>
    public IReadOnlyList<GiftBox> ToBoxes() =>
        [.. Boxes.Select((box, index) => new GiftBox(
            string.IsNullOrWhiteSpace(box.Name) ? $"Box {index + 1}" : box.Name.Trim(),
            box.Length,
            box.Width,
            box.Height))];
}

/// <summary>
/// One row of the boxes grid. The rules for its fields live in the page's MudForm validation
/// funcs, which apply the limits above — there is no second copy here to drift out of step.
/// </summary>
public sealed class BoxInput
{
    private const double DefaultLength = 9;
    private const double DefaultWidth = 6;
    private const double DefaultHeight = 1.5;

    public string? Name { get; set; }

    public double Length { get; set; } = DefaultLength;

    public string LengthText { get; set; } =
        LengthFormat.FormatInput(DefaultLength, LengthUnit.Inches);

    public double Width { get; set; } = DefaultWidth;

    public string WidthText { get; set; } =
        LengthFormat.FormatInput(DefaultWidth, LengthUnit.Inches);

    public double Height { get; set; } = DefaultHeight;

    public string HeightText { get; set; } =
        LengthFormat.FormatInput(DefaultHeight, LengthUnit.Inches);
}
