using WrapCal.Common;

namespace WrapCal.Features.PlanWrap;

/// <summary>
/// Turns boxes plus roll options into a cut plan. Ported from the reference implementation at the
/// repository root; all maths runs in centimeters, converted in once and out once so the packing
/// code stays free of units.
/// </summary>
public static class PlanWrapLogic
{
    /// <summary>
    /// How much work the search may cost, in units of "boxes × iterations". Packing is quadratic
    /// in the number of boxes, so a fixed iteration count turns a long list into seconds of
    /// blocked work — 2000 boxes at 500 iterations measured 25s, enough to freeze the page
    /// handling the click. A short list keeps every iteration it asked for; a long one trades
    /// iterations for staying responsive.
    /// </summary>
    private const int SearchWorkBudget = 50_000;

    /// <summary>One legal way to cut a sheet: its size, and the box axis it wraps about.</summary>
    internal readonly record struct SheetOption(double Width, double Length, int Axis);

    public static Result<WrapPlan> Plan(IReadOnlyList<GiftBox> inputBoxes, WrapOptions inputOptions)
    {
        if (inputOptions.RollWidth <= 0)
        {
            return Result<WrapPlan>.Failure("roll.width", "Roll width must be positive.");
        }

        if (inputOptions.OverlapMargin < 0)
        {
            return Result<WrapPlan>.Failure("overlap.margin", "Overlap margin cannot be negative.");
        }

        if (inputOptions.SearchIterations is < 0)
        {
            return Result<WrapPlan>.Failure("options.iterations", "Search iterations cannot be negative.");
        }

        if (inputBoxes.Any(box => box.Length <= 0 || box.Width <= 0 || box.Height <= 0))
        {
            return Result<WrapPlan>.Failure("box.dimensions", "All box dimensions must be positive.");
        }

        // Same limit the form enforces through its Add button, restated for callers that bypass
        // the form — one const, so there is nothing to drift.
        if (inputBoxes.Count > PlanWrapInput.MaxBoxCount)
        {
            return Result<WrapPlan>.Failure(
                "boxes.count",
                $"A plan can hold at most {PlanWrapInput.MaxBoxCount} boxes.");
        }

        LengthUnit unit = inputOptions.InputUnit;
        WrapOptions options = inputOptions with
        {
            RollWidth = UnitConverter.ToCm(inputOptions.RollWidth, unit),
            OverlapMargin = UnitConverter.ToCm(inputOptions.OverlapMargin, unit),
            InputUnit = LengthUnit.Centimeters,
        };

        List<GiftBox> boxes =
        [
            .. inputBoxes.Select(box => new GiftBox(
                box.Name,
                UnitConverter.ToCm(box.Length, unit),
                UnitConverter.ToCm(box.Width, unit),
                UnitConverter.ToCm(box.Height, unit))),
        ];

        if (boxes.Count == 0)
        {
            // No paper is used, so nothing can be said to be efficient — reporting the empty
            // ratio as 100% would read as a perfect plan.
            return Result<WrapPlan>.Success(new WrapPlan(
                [],
                UnitConverter.FromCm(options.RollWidth, inputOptions.OutputUnit),
                0,
                0,
                0,
                0,
                inputOptions.OutputUnit));
        }

        List<List<SheetOption>> optionsPerBox = [.. boxes.Select(box => SheetOptions(box, options))];

        for (int i = 0; i < boxes.Count; i++)
        {
            if (optionsPerBox[i].Count == 0)
            {
                return Result<WrapPlan>.Failure(
                    "box.too-wide",
                    $"'{boxes[i].Name}' cannot be wrapped in one sheet: every orientation is wider than the roll.");
            }
        }

        optionsPerBox = UniformPieces(boxes, optionsPerBox);

        // Deterministic first guess (tallest first), then the search. Seeded, so a given plan is
        // reproducible.
        var random = new Random(options.Seed);
        List<int> order =
        [
            .. Enumerable.Range(0, boxes.Count)
                .OrderByDescending(i => optionsPerBox[i].Min(option => option.Length)),
        ];

        int budget = Math.Max(1, SearchWorkBudget / boxes.Count);

        int iterations = options.SearchIterations is { } cap ? Math.Min(cap, budget) : budget;

        List<ShelfPacker.Shelf> best = ShelfPacker.Solve(
            order, optionsPerBox, options.RollWidth, iterations, random);

        // Largest pieces first: the biggest sheet is cut from the start of the roll, leaving the
        // biggest unused gaps at the far end. Ordering the shelves changes neither the roll length
        // nor the paper cut, so it is applied after the solver has found the arrangement — and it
        // is by size, never by the order the boxes were typed in.
        best =
        [
            .. best.OrderByDescending(LargestSheetArea)
                .ThenByDescending(shelf => shelf.Height),
        ];

        // Each shelf starts where the one before it ended, so Y falls out of the heights rather
        // than being stored on the shelf — the search moves pieces between shelves, and a stored
        // Y would have to be kept in step through every move.
        List<CutSection> sections = [];
        double bestLength = 0;

        foreach (ShelfPacker.Shelf shelf in best)
        {
            foreach ((int itemIndex, SheetOption option, double x) in shelf.Placed)
            {
                sections.Add(new CutSection(
                    boxes[itemIndex].Name,
                    x,
                    bestLength,
                    option.Width,
                    option.Length,
                    DescribeWrap(boxes[itemIndex], option.Axis, inputOptions.OutputUnit)));
            }

            bestLength += shelf.Height;
        }

        double paperCut = sections.Sum(section => section.Width * section.Length);
        double rollArea = bestLength * options.RollWidth;
        double efficiency = rollArea > 0 ? paperCut / rollArea : 1;

        LengthUnit outputUnit = inputOptions.OutputUnit;
        double scale = UnitConverter.FromCm(1, outputUnit);
        double ToOutput(double centimeters) => UnitConverter.FromCm(centimeters, outputUnit);
        double AreaToOutput(double squareCentimeters) => squareCentimeters * scale * scale;

        List<CutSection> converted =
        [
            .. sections.Select(section => section with
            {
                X = ToOutput(section.X),
                Y = ToOutput(section.Y),
                Width = ToOutput(section.Width),
                Length = ToOutput(section.Length),
            }),
        ];

        return Result<WrapPlan>.Success(new WrapPlan(
            converted,
            ToOutput(options.RollWidth),
            ToOutput(bestLength),
            AreaToOutput(paperCut),
            // Clamped: the sum of the pieces can exceed the roll's own area by a rounding step,
            // and negative waste reads as a bug in the plan rather than in the floats.
            AreaToOutput(Math.Max(0, rollArea - paperCut)),
            efficiency,
            outputUnit));
    }

    /// <summary>The biggest piece of paper on a shelf, which is what ranks the shelf's place.</summary>
    private static double LargestSheetArea(ShelfPacker.Shelf shelf) =>
        shelf.Placed.Max(placed => placed.Option.Width * placed.Option.Length);

    /// <summary>
    /// How to orient the cut sheet against the box, named by the box's own sides. The roll is no
    /// use as a reference: by the time anyone wraps, the sheet is cut off it.
    /// </summary>
    private static string DescribeWrap(GiftBox box, int axisIndex, LengthUnit unit)
    {
        double[] dimensions = [box.Length, box.Width, box.Height];

        // The two sides the paper has to go around: the cross-section at this axis.
        double first = UnitConverter.FromCm(dimensions[(axisIndex + 1) % 3], unit);
        double second = UnitConverter.FromCm(dimensions[(axisIndex + 2) % 3], unit);
        string label = unit == LengthUnit.Centimeters ? "cm" : "in";

        return $"Wrapped around the box's {LengthFormat.Format(first, unit)} × "
            + $"{LengthFormat.Format(second, unit)} {label} sides.";
    }

    /// <summary>
    /// Every distinct sheet size that wraps this box and fits across the roll, narrowed to the
    /// axis along the box's longest side — the narrowest cross-section — when any sheet on that
    /// axis fits.
    /// </summary>
    internal static List<SheetOption> SheetOptions(GiftBox box, WrapOptions options)
    {
        double[] dimensions = [box.Length, box.Width, box.Height];
        List<SheetOption> result = [];

        for (int axisIndex = 0; axisIndex < 3; axisIndex++)
        {
            double axis = dimensions[axisIndex];
            double p = dimensions[(axisIndex + 1) % 3];
            double q = dimensions[(axisIndex + 2) % 3];

            // Each sheet dimension has exactly one overlap to close, so the margin is added
            // once to each — not once per edge.
            //
            //  around the cross-section: the two ends of the wrap lap over each other
            //  along the box: the flaps folded onto each end face meet in the middle, and
            //  without the margin they only just meet — there is no lap at all
            double circumference = (2 * (p + q)) + options.OverlapMargin;

            // The fold-over closes the end face, a p x q rectangle, and the paper hangs past it
            // by the same distance all the way round — so folding in gives a frame of that width.
            // The face is covered as soon as the two flaps across its SHORTER side meet, at half
            // of it per end: the longer direction needs nothing extra, because those same flaps
            // already span it. Taking the longer side instead is what cut 41% too much paper off
            // a book — the fold-over allowance is min(p, q), not max(p, q).
            double axisLength = axis + Math.Min(p, q) + options.OverlapMargin;

            // The sheet is cut to the next mark the output unit can show — 1/8 in or 1 mm — so
            // every figure in the plan is one a ruler can mark. Rounding the sheet before it is
            // packed — rather than only when it is printed — keeps the strips, the positions and
            // the roll length adding up to what the reader sees.
            circumference = LengthFormat.RoundUpCm(circumference, options.OutputUnit);
            axisLength = LengthFormat.RoundUpCm(axisLength, options.OutputUnit);

            if (circumference <= options.RollWidth + 1e-9)
            {
                result.Add(new SheetOption(circumference, axisLength, axisIndex));
            }

            if (axisLength <= options.RollWidth + 1e-9)
            {
                result.Add(new SheetOption(axisLength, circumference, axisIndex));
            }
        }

        // The paper wraps around the narrowest cross-section — the two shorter sides — with the
        // longest side running along the sheet. Left to the packer, the shortest strip wins
        // instead: a sheet wrapping around the long side puts that long side across the roll and
        // only a short dimension down it, so a 4 x 1.875 x 0.075 in box was cut to wrap around
        // its 4 in length rather than its 1.875 in width. The rule is symmetric in the three
        // dimensions on purpose: permuting a box's sides describes the same box, and must get
        // the same sheet. Only when no sheet on that axis fits the roll are the other axes
        // considered at all, so a box is never reported unwrappable because its natural sheet
        // is too wide.
        int longest = 0;

        for (int i = 1; i < 3; i++)
        {
            if (dimensions[i] > dimensions[longest])
            {
                longest = i;
            }
        }

        List<SheetOption> preferred = [.. result.Where(option => option.Axis == longest)];
        List<SheetOption> candidates = preferred.Count > 0 ? preferred : result;

        List<SheetOption> distinct =
        [
            .. candidates
                .GroupBy(option => (Math.Round(option.Width, 6), Math.Round(option.Length, 6)))
                .Select(group => group.First()),
        ];

        // Drop any sheet that another sheet for the same box dominates — one no wider and no
        // longer. It fits wherever the larger one fits without making the shelf taller, so
        // cutting it can never shorten the roll; it only spends paper, which is the thing the
        // plan exists to conserve. A box always keeps at least one option: nothing can dominate
        // a sheet that is already the smallest in each direction.
        return [.. distinct.Where(option => !distinct.Any(other => Dominates(other, option)))];
    }

    /// <summary>
    /// Gives every box of the same size the same piece of paper: a plan is instructions for someone
    /// with scissors, and identical presents cut from differently sized sheets reads as a mistake.
    /// Each group keeps its best single sheet, both rotations included, so pieces can still share a
    /// shelf.
    /// </summary>
    private static List<List<SheetOption>> UniformPieces(
        List<GiftBox> boxes,
        List<List<SheetOption>> optionsPerBox)
    {
        List<SheetOption>[] result = [.. optionsPerBox];

        // Grouped on the dimensions alone, in any order: a box entered 9 x 6 x 1.5 and one
        // entered 6 x 9 x 1.5 are the same size, and the name is only a label for the reader.
        foreach (IGrouping<(double, double, double), int> group in Enumerable.Range(0, boxes.Count)
                     .GroupBy(i => SortedDimensions(boxes[i])))
        {
            int[] members = [.. group];

            // A box nobody has to agree with keeps every sheet it could be cut to. Narrowing a
            // group of one was a real mistake here: it threw away the sheet that pairs with a
            // neighbouring box, and a crate that could have shared a strip with a cube beside it
            // was pushed onto a strip of its own.
            if (members.Length < 2)
            {
                continue;
            }

            List<SheetOption> options = optionsPerBox[members[0]];

            SheetOption chosen = options.OrderBy(option => option.Length)
                .ThenByDescending(option => option.Width)
                .First();

            // A piece is the paper, not the way it is laid down, so the transposed sheet is the
            // same piece and stays — that is what lets two of them sit side by side. Each member
            // keeps its own option records, because an option's axis is relative to that box's
            // own side order, and a permuted box names a different pair of sides.
            foreach (int index in members)
            {
                result[index] =
                [
                    .. optionsPerBox[index].Where(option =>
                        (Near(option.Width, chosen.Width) && Near(option.Length, chosen.Length))
                        || (Near(option.Width, chosen.Length) && Near(option.Length, chosen.Width))),
                ];
            }
        }

        return [.. result];

        static (double, double, double) SortedDimensions(GiftBox box)
        {
            double[] dimensions =
            [
                Math.Round(box.Length, 6),
                Math.Round(box.Width, 6),
                Math.Round(box.Height, 6),
            ];
            Array.Sort(dimensions);
            return (dimensions[0], dimensions[1], dimensions[2]);
        }

        static bool Near(double a, double b) => Math.Abs(a - b) <= 1e-9;
    }

    /// <summary>
    /// Strictly better on both counts, or equal on one and better on the other. Requiring one
    /// strict improvement is what keeps two sheets a hair apart from dominating each other and
    /// leaving the box with no option at all.
    /// </summary>
    private static bool Dominates(SheetOption candidate, SheetOption option) =>
        candidate.Width <= option.Width + 1e-9
        && candidate.Length <= option.Length + 1e-9
        && (candidate.Width < option.Width - 1e-9 || candidate.Length < option.Length - 1e-9);
}
