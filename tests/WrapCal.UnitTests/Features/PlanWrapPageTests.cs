using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using WrapCal.Features.PlanWrap;

namespace WrapCal.UnitTests;

/// <summary>
/// The page is built from MudBlazor components now, so the selectors follow what those render:
/// <c>data-testid</c> lands on the input element itself, numeric fields are text inputs, and the
/// unit picker is a MudSelect rather than a native &lt;select&gt;. The fields update as the reader
/// types (<c>Immediate</c>), and the plan follows after a short debounce; validation reports when
/// a field is left or when that debounce settles.
/// </summary>
public class PlanWrapPageTests : WrapCalBunitContext
{
    private const string RollWidth = "[data-testid='roll-width']";
    private const string OverlapMargin = "[data-testid='overlap-margin']";
    private const string UnitSelect = "[data-testid='unit-select']";
    private const string PlanStatus = "[data-testid='plan-status']";
    private const string PlanStale = "[data-testid='plan-stale']";
    private const string PlanError = "[data-testid='plan-error']";
    private const string Diagram = "[data-testid='diagram']";
    private const string Sections = "[data-testid='sections']";
    private const string BoxLength = "[data-testid='box-length']";
    private const string BoxWidth = "[data-testid='box-width']";
    private const string BoxHeight = "[data-testid='box-height']";
    private const string BoxName = "[data-testid='box-name']";

    private static readonly TimeSpan _planWait = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Renders the page and waits for the initial plan the page opens with. Every test that
    /// starts from a plan uses this, because the first plan is produced after the first render.
    /// </summary>
    private async Task<IRenderedComponent<PlanWrap>> RenderWithPlanAsync()
    {
        var cut = Render<PlanWrap>();

        await cut.WaitForStateAsync(() => cut.FindAll(Diagram).Count == 1, _planWait);

        return cut;
    }

    [Test]
    public void Plan_page_renders_the_roll_inputs()
    {
        var cut = Render<PlanWrap>();

        // Find throws when the element is absent, so reaching the end is the assertion.
        cut.Find(RollWidth);
        cut.Find(OverlapMargin);
        cut.Find(UnitSelect);
        cut.Find(PlanStatus);
    }

    [Test]
    public async Task Plan_page_has_one_level_one_heading()
    {
        var cut = Render<PlanWrap>();

        // A page with no heading element is one a screen reader cannot skim. MudText renders a
        // <p> unless HtmlTag says otherwise, which is exactly how this page ended up with no
        // heading at all.
        var headings = cut.FindAll("h1");

        await Assert.That(headings.Count).IsEqualTo(1);
        await Assert.That(headings[0].TextContent).IsEqualTo("Wrapping Paper Planner");
    }

    [Test]
    public async Task Plan_page_starts_with_a_single_box_row()
    {
        var cut = Render<PlanWrap>();

        await Assert.That(cut.FindAll("[data-testid='box-name']").Count).IsEqualTo(1);
    }

    [Test]
    public async Task Opens_with_a_plan_and_a_diagram()
    {
        var cut = await RenderWithPlanAsync();

        await Assert.That(cut.FindAll(Sections).Count).IsEqualTo(1);
        await Assert.That(cut.FindAll(Diagram).Count).IsEqualTo(1);
        await Assert.That(cut.FindAll(PlanError).Count).IsEqualTo(0);
        await Assert.That(cut.FindAll(PlanStale).Count).IsEqualTo(0);
    }

    [Test]
    public async Task Shows_an_error_and_keeps_the_last_plan_stale_when_a_box_is_too_large()
    {
        var cut = await RenderWithPlanAsync();

        foreach (string dimension in new[] { "box-length", "box-width", "box-height" })
        {
            await cut.Find($"[data-testid='{dimension}']").InputAsync("500");
        }

        await cut.WaitForStateAsync(() => cut.FindAll(PlanError).Count == 1, _planWait);

        await Assert.That(cut.FindAll(PlanError).Count).IsEqualTo(1);
        await Assert.That(cut.FindAll(Diagram).Count).IsEqualTo(1);
        await Assert.That(cut.FindAll(Sections).Count).IsEqualTo(1);
        await Assert.That(cut.FindAll(PlanStale).Count).IsEqualTo(1);
    }

    [Test]
    public async Task Changing_units_converts_every_entered_length()
    {
        var cut = Render<PlanWrap>();

        await SelectUnitAsync(cut, LengthUnit.Centimeters);

        // 30in, 0.5in, and a 9 x 6 x 1.5in box, restated in centimeters on the nearest
        // millimeter: 0.5in is 1.27cm, 9in is 22.86cm, 6in is 15.24cm, 1.5in is 3.81cm.
        await Assert.That(cut.Find(RollWidth).GetAttribute("value")).IsEqualTo("76.2");
        await Assert.That(cut.Find(OverlapMargin).GetAttribute("value")).IsEqualTo("1.3");

        await Assert.That(cut.Find("[data-testid='box-length']").GetAttribute("value")).IsEqualTo("22.9");
        await Assert.That(cut.Find("[data-testid='box-width']").GetAttribute("value")).IsEqualTo("15.2");
        await Assert.That(cut.Find("[data-testid='box-height']").GetAttribute("value")).IsEqualTo("3.8");
    }

    [Test]
    public async Task Rounds_converted_centimeters_to_the_nearest_eighth()
    {
        var cut = Render<PlanWrap>();

        await SelectUnitAsync(cut, LengthUnit.Centimeters);
        await cut.Find(RollWidth).InputAsync("10");
        await SelectUnitAsync(cut, LengthUnit.Inches);

        // 10 cm is 3.9370078... inches, nearer 3 7/8 than 4.
        await Assert.That(cut.Find(RollWidth).GetAttribute("value")).IsEqualTo("3 7/8");
    }

    [Test]
    public async Task Rounds_converted_inches_to_the_nearest_millimeter()
    {
        var cut = Render<PlanWrap>();

        await cut.Find(RollWidth).InputAsync("1/8");
        await cut.Find(RollWidth).BlurAsync();

        await SelectUnitAsync(cut, LengthUnit.Centimeters);

        // 1/8 in is 3.175 mm, nearer 3 mm than 4.
        await Assert.That(cut.Find(RollWidth).GetAttribute("value")).IsEqualTo("0.3");

        await SelectUnitAsync(cut, LengthUnit.Inches);

        // And the nearest eighth brings the eighth straight back.
        await Assert.That(cut.Find(RollWidth).GetAttribute("value")).IsEqualTo("1/8");
    }

    [Test]
    public async Task Switching_units_repeatedly_does_not_change_the_size()
    {
        var cut = Render<PlanWrap>();

        string[] fields =
        [
            RollWidth,
            OverlapMargin,
            "[data-testid='box-length']",
            "[data-testid='box-width']",
            "[data-testid='box-height']",
        ];

        string[] original =
            [.. fields.Select(field => cut.Find(field).GetAttribute("value") ?? string.Empty)];

        for (int i = 0; i < 3; i++)
        {
            await SelectUnitAsync(cut, LengthUnit.Centimeters);
            await SelectUnitAsync(cut, LengthUnit.Inches);
        }

        for (int i = 0; i < fields.Length; i++)
        {
            await Assert.That(cut.Find(fields[i]).GetAttribute("value")).IsEqualTo(original[i]);
        }
    }

    [Test]
    public async Task Rounds_cm_input_up_to_the_next_millimeter_when_the_field_is_left()
    {
        var cut = Render<PlanWrap>();

        await SelectUnitAsync(cut, LengthUnit.Centimeters);
        await cut.Find(RollWidth).InputAsync("12.34");
        await cut.Find(RollWidth).BlurAsync();

        await Assert.That(cut.Find(RollWidth).GetAttribute("value")).IsEqualTo("12.4");

        await cut.Find(BoxHeight).InputAsync("0.05");
        await cut.Find(BoxHeight).BlurAsync();

        // 0.05 cm is just over no millimeter at all, so it snaps to the smallest one — which is
        // also the lower limit, so the field is accepted.
        await Assert.That(cut.Find(BoxHeight).GetAttribute("value")).IsEqualTo("0.1");
        await Assert.That(cut.Markup.Contains("Height must be between")).IsFalse();
    }

    [Test]
    public async Task Accepts_a_fraction_in_an_inch_field()
    {
        var cut = Render<PlanWrap>();

        await cut.Find(RollWidth).InputAsync("30 1/8");
        await cut.Find(RollWidth).BlurAsync();

        await Assert.That(cut.Find(RollWidth).GetAttribute("value")).IsEqualTo("30 1/8");

        await cut.WaitForStateAsync(
            () => Math.Abs(cut.FindComponent<WrapPlanView>().Instance.Plan.RollWidth - 30.125) < 1e-6,
            _planWait);
    }

    [Test]
    public async Task Shows_a_typed_decimal_as_the_next_eighth_when_the_field_is_left()
    {
        var cut = Render<PlanWrap>();

        await cut.Find(BoxHeight).InputAsync("0.075");
        await cut.Find(BoxHeight).BlurAsync();

        await Assert.That(cut.Find(BoxHeight).GetAttribute("value")).IsEqualTo("1/8");
    }

    [Test]
    public async Task Reports_text_that_is_not_a_number_or_fraction()
    {
        var cut = Render<PlanWrap>();

        await cut.Find(RollWidth).InputAsync("abc");
        await cut.Find(RollWidth).BlurAsync();

        await Assert.That(cut.Markup).Contains("Roll Width must be a number or a fraction, such as 4 1/8.");
    }

    [Test]
    public async Task Drops_characters_a_length_field_cannot_hold()
    {
        // The reported case: a backtick could be typed into any length field. Each field filters
        // as it is typed, so the character never stays in the value at all.
        var cut = Render<PlanWrap>();

        string[] fields =
        [
            RollWidth,
            OverlapMargin,
            "[data-testid='box-length']",
            "[data-testid='box-width']",
            "[data-testid='box-height']",
        ];

        foreach (string field in fields)
        {
            await cut.Find(field).InputAsync("4` 1/8");

            await Assert.That(cut.Find(field).GetAttribute("value")).IsEqualTo("4 1/8");
        }
    }

    [Test]
    public async Task Drops_a_stray_character_even_when_the_value_stays_the_same()
    {
        var cut = Render<PlanWrap>();

        // Typing a backtick after the default 9 leaves the number as it was — the case where a
        // focused MudTextField kept its in-progress text and showed "9`" instead of the cleaned
        // value, because the cleaned value was equal to the one already rendered.
        await cut.Find(BoxLength).InputAsync("9`");
        await Assert.That(cut.Find(BoxLength).GetAttribute("value")).IsEqualTo("9");

        await cut.Find(RollWidth).InputAsync("30`");
        await Assert.That(cut.Find(RollWidth).GetAttribute("value")).IsEqualTo("30");

        await cut.Find(OverlapMargin).InputAsync("1/2`");
        await Assert.That(cut.Find(OverlapMargin).GetAttribute("value")).IsEqualTo("1/2");
    }

    [Test]
    public async Task Filtering_a_stray_character_does_not_rebuild_the_plan()
    {
        var cut = await RenderWithPlanAsync();
        string before = cut.Find(PlanStatus).GetAttribute("data-input-revision") ?? string.Empty;

        await cut.Find(RollWidth).InputAsync("30`");
        await cut.Find(BoxLength).InputAsync("9`");

        await Assert.That(cut.Find(RollWidth).GetAttribute("value")).IsEqualTo("30");
        await Assert.That(cut.Find(BoxLength).GetAttribute("value")).IsEqualTo("9");
        await Assert.That(cut.Find(PlanStatus).GetAttribute("data-input-revision")).IsEqualTo(before);
        await Assert.That(cut.FindAll(PlanStale).Count).IsEqualTo(0);
    }

    [Test]
    public async Task Orders_the_box_dimensions_width_then_length_then_height()
    {
        var cut = Render<PlanWrap>();

        List<string?> order =
        [
            .. cut.FindAll("[data-testid='box-row'] input")
                .Select(input => input.GetAttribute("data-testid"))
                .Where(id => id is "box-width" or "box-length" or "box-height"),
        ];

        await Assert.That(order.Count).IsEqualTo(3);
        await Assert.That(order[0]).IsEqualTo("box-width");
        await Assert.That(order[1]).IsEqualTo("box-length");
        await Assert.That(order[2]).IsEqualTo("box-height");
    }

    [Test]
    public async Task Shows_inch_lengths_in_the_plan_as_fractions()
    {
        var cut = await RenderWithPlanAsync();

        // Defaults: 9 x 6 x 1 1/2 in box on a 30 in roll, 1/2 in overlap. The sheet wraps around
        // the 6 x 1 1/2 cross-section: 2 * (6 + 1.5) + 0.5 = 15 1/2 around, 9 + 1.5 + 0.5 = 11
        // along.
        string table = cut.Find(Sections).TextContent ?? string.Empty;

        await Assert.That(table).Contains("15 1/2");
        await Assert.That(table).Contains("11");
        await Assert.That(cut.Find("[data-testid='roll-length']").TextContent).IsEqualTo("11");
    }

    [Test]
    public async Task Changing_units_updates_the_plan_to_the_new_units()
    {
        var cut = await RenderWithPlanAsync();

        await SelectUnitAsync(cut, LengthUnit.Centimeters);

        await cut.WaitForStateAsync(
            () => cut.FindComponent<WrapPlanView>().Instance.Plan.Unit == LengthUnit.Centimeters,
            _planWait);

        await Assert.That(cut.FindAll(Diagram).Count).IsEqualTo(1);
        await Assert.That(cut.FindAll(PlanStale).Count).IsEqualTo(0);
    }

    [Test]
    public async Task Reports_a_bad_box_dimension_when_the_field_is_left()
    {
        var cut = Render<PlanWrap>();

        await cut.Find(BoxLength).InputAsync("0");
        await cut.Find(BoxLength).BlurAsync();

        await Assert.That(cut.Markup).Contains("Length must be between 0.1 and 1000.");
    }

    [Test]
    public async Task Clears_the_box_message_once_the_dimension_is_fixed()
    {
        var cut = Render<PlanWrap>();

        await cut.Find(BoxLength).InputAsync("0");
        await cut.Find(BoxLength).BlurAsync();
        await Assert.That(cut.Markup).Contains("Length must be between 0.1 and 1000.");

        await cut.Find(BoxLength).InputAsync("9");
        await cut.Find(BoxLength).BlurAsync();
        await Assert.That(cut.Markup.Contains("Length must be between 0.1 and 1000.")).IsFalse();
    }

    [Test]
    public async Task Reports_roll_option_problems_when_the_field_is_left()
    {
        // A roll option reports when its field is left, without a Plan action to submit.
        var cut = Render<PlanWrap>();

        await cut.Find(RollWidth).InputAsync("0");
        await cut.Find(RollWidth).BlurAsync();

        await Assert.That(cut.Markup).Contains("Roll Width must be between 1 and 1000.");
    }

    [Test]
    public async Task Reports_an_overlap_margin_outside_its_range()
    {
        var cut = Render<PlanWrap>();

        await cut.Find(OverlapMargin).InputAsync("200");
        await cut.Find(OverlapMargin).BlurAsync();

        await Assert.That(cut.Markup).Contains("Overlap Margin must be between 0 and 100.");

        // A range has two ends, and the message alone cannot tell which one was tripped, so the
        // valid value in between is what proves both sides are checked.
        await cut.Find(OverlapMargin).InputAsync("10");
        await cut.Find(OverlapMargin).BlurAsync();
        await Assert.That(cut.Markup.Contains("Overlap Margin must be between")).IsFalse();

        await cut.Find(OverlapMargin).InputAsync("-1");
        await cut.Find(OverlapMargin).BlurAsync();

        await Assert.That(cut.Markup).Contains("Overlap Margin must be between 0 and 100.");
    }

    [Test]
    public async Task Reports_a_bad_box_width()
    {
        var cut = Render<PlanWrap>();

        await cut.Find(BoxWidth).InputAsync("0");
        await cut.Find(BoxWidth).BlurAsync();

        // The whole message, upper bound included: "Width must be between" is a substring of the
        // roll width's message, so a shorter assertion here would pass on the wrong field's text.
        await Assert.That(cut.Markup).Contains("Width must be between 0.1 and 1000.");
    }

    [Test]
    public async Task Reports_a_bad_box_height()
    {
        var cut = Render<PlanWrap>();

        await cut.Find(BoxHeight).InputAsync("0");
        await cut.Find(BoxHeight).BlurAsync();

        await Assert.That(cut.Markup).Contains("Height must be between 0.1 and 1000.");
    }

    [Test]
    public async Task Reports_a_roll_wider_than_the_limit()
    {
        var cut = Render<PlanWrap>();

        await cut.Find(RollWidth).InputAsync("1000.1");
        await cut.Find(RollWidth).BlurAsync();

        await Assert.That(cut.Markup).Contains("Roll Width must be between 1 and 1000.");
    }

    [Test]
    public async Task Reports_a_name_longer_than_the_limit()
    {
        var cut = Render<PlanWrap>();

        await cut.Find(BoxName).InputAsync(new string('x', PlanWrapInput.MaxNameLength + 1));
        await cut.Find(BoxName).BlurAsync();

        await Assert.That(cut.Markup).Contains("Name must be 50 characters or fewer.");

        // The limit is inclusive, so a name exactly at it is allowed.
        await cut.Find(BoxName).InputAsync(new string('x', PlanWrapInput.MaxNameLength));
        await cut.Find(BoxName).BlurAsync();

        await Assert.That(cut.Markup.Contains("Name must be 50 characters or fewer.")).IsFalse();
    }

    [Test]
    public async Task Measures_the_name_after_trimming_it()
    {
        // The rule trims before measuring, so padding a name to the limit is fine and padding it
        // past the limit is not — the two differ only in whitespace, which is exactly what a
        // length check on the raw text would get wrong.
        string atLimit = new('x', PlanWrapInput.MaxNameLength);
        var cut = Render<PlanWrap>();

        await cut.Find(BoxName).InputAsync($"   {atLimit}   ");
        await cut.Find(BoxName).BlurAsync();

        await Assert.That(cut.Markup.Contains("Name must be 50 characters or fewer.")).IsFalse();

        await cut.Find(BoxName).InputAsync($"   {atLimit}x   ");
        await cut.Find(BoxName).BlurAsync();

        await Assert.That(cut.Markup).Contains("Name must be 50 characters or fewer.");
    }

    [Test]
    public async Task Reports_every_bad_field_at_once()
    {
        // One message per field, not one per submit: a person fixing a row usually has more than
        // one thing wrong with it, and being told one at a time is a loop of failed submits.
        var cut = Render<PlanWrap>();

        await cut.Find(BoxLength).InputAsync("0");
        await cut.Find(BoxLength).BlurAsync();
        await cut.Find(BoxWidth).InputAsync("0");
        await cut.Find(BoxWidth).BlurAsync();

        await Assert.That(cut.Markup).Contains("Length must be between 0.1 and 1000.");
        await Assert.That(cut.Markup).Contains("Width must be between 0.1 and 1000.");
    }

    [Test]
    public async Task Accepts_values_exactly_on_the_limits()
    {
        // Every rule is written `value is < Min or > Max`, so a value sitting exactly on a limit
        // is valid. That is the off-by-one this shape of guard invites, so each end of each rule
        // is pinned — including the lower ends, which are one character away from the bounds
        // above them and would otherwise go untested.
        var cut = Render<PlanWrap>();

        foreach (string atLimit in (string[])["1", "1000"])
        {
            await cut.Find(RollWidth).InputAsync(atLimit);
            await cut.Find(RollWidth).BlurAsync();
            await Assert.That(cut.Markup.Contains("Roll Width must be between")).IsFalse();
        }

        foreach (string atLimit in (string[])["0", "100"])
        {
            await cut.Find(OverlapMargin).InputAsync(atLimit);
            await cut.Find(OverlapMargin).BlurAsync();
            await Assert.That(cut.Markup.Contains("Overlap Margin must be between")).IsFalse();
        }

        foreach (string atLimit in (string[])["0.1", "1000"])
        {
            await cut.Find(BoxLength).InputAsync(atLimit);
            await cut.Find(BoxLength).BlurAsync();
            await cut.Find(BoxWidth).InputAsync(atLimit);
            await cut.Find(BoxWidth).BlurAsync();
            await cut.Find(BoxHeight).InputAsync(atLimit);
            await cut.Find(BoxHeight).BlurAsync();

            await Assert.That(cut.Markup.Contains("must be between")).IsFalse();
        }
    }

    [Test]
    public async Task Rejects_a_dimension_just_past_the_limit()
    {
        // The companion to the boundary test: a guard that accepted everything would pass that
        // one, so the far side of the same limit has to be pinned too.
        var cut = Render<PlanWrap>();

        await cut.Find(BoxLength).InputAsync("1000.1");
        await cut.Find(BoxLength).BlurAsync();

        await Assert.That(cut.Markup).Contains("Length must be between 0.1 and 1000.");

        // On a 1 mm grid the smallest positive centimeter value is the lower limit itself, so
        // the limit is crossed from below only by a negative value.
        await SelectUnitAsync(cut, LengthUnit.Centimeters);
        await cut.Find(BoxWidth).InputAsync("-0.1");
        await cut.Find(BoxWidth).BlurAsync();

        await Assert.That(cut.Markup).Contains("Width must be between 0.1 and 1000.");
    }

    [Test]
    public async Task Keeps_the_last_plan_stale_when_a_box_dimension_is_invalid()
    {
        var cut = await RenderWithPlanAsync();

        await cut.Find(BoxLength).InputAsync("0");
        await cut.Find(BoxLength).BlurAsync();

        // Field-level validation blocks the planner; the last plan stays on screen, marked
        // stale, rather than vanishing under the reader.
        await Assert.That(cut.FindAll(Diagram).Count).IsEqualTo(1);
        await Assert.That(cut.FindAll(PlanError).Count).IsEqualTo(0);
        await Assert.That(cut.FindAll(PlanStale).Count).IsEqualTo(1);
        await Assert.That(cut.Markup).Contains("Length must be between 0.1 and 1000.");
    }

    [Test]
    public async Task Defaults_to_the_roll_continuing_upwards()
    {
        var cut = await RenderWithPlanAsync();

        string? diagram = cut.Find(Diagram).TextContent;

        await Assert.That(diagram).Contains("↑ Roll continues");
    }

    [Test]
    public async Task Updates_the_plan_when_a_field_changes()
    {
        var cut = await RenderWithPlanAsync();

        await cut.Find(BoxLength).InputAsync("18");

        // A 9 x 6 x 1.5 box takes an 8-long sheet; lengthening it to 18 takes a 15.5-long one.
        await cut.WaitForStateAsync(
            () => Math.Abs(cut.FindComponent<WrapPlanView>().Instance.Plan.Sections[0].Length - 15.5) < 1e-6,
            _planWait);

        await Assert.That(cut.FindAll(Diagram).Count).IsEqualTo(1);
        await Assert.That(cut.FindAll(PlanStale).Count).IsEqualTo(0);
    }

    [Test]
    public async Task Updates_the_plan_when_a_box_is_added()
    {
        var cut = await RenderWithPlanAsync();

        await cut.Find("[data-testid='add-box']").ClickAsync();

        await cut.WaitForStateAsync(
            () => cut.FindComponent<WrapPlanView>().Instance.Plan.Sections.Count == 2,
            _planWait);

        await Assert.That(cut.FindAll(Diagram).Count).IsEqualTo(1);
    }

    [Test]
    public async Task Stops_offering_new_rows_at_the_box_limit()
    {
        // The planner is quadratic in the box count, so an uncapped list is a way to make the
        // page that is showing it unresponsive. The cap is the form's half of that guard.
        var cut = Render<PlanWrap>();

        for (int i = 1; i < PlanWrapInput.MaxBoxCount; i++)
        {
            await cut.Find("[data-testid='add-box']").ClickAsync();
        }

        await Assert.That(cut.FindAll("[data-testid='box-name']").Count)
            .IsEqualTo(PlanWrapInput.MaxBoxCount);
        await Assert.That(cut.Find("[data-testid='add-box']").HasAttribute("disabled")).IsTrue();
    }

    [Test]
    public async Task Refuses_a_box_past_the_limit_when_the_page_is_driven_directly()
    {
        // Past the limit the button is disabled, so a click cannot reach the page at all — this is
        // the path in, and the guard is what keeps the limit a rule rather than a rendering detail.
        var cut = Render<PlanWrap>();

        for (int i = 1; i < PlanWrapInput.MaxBoxCount; i++)
        {
            await cut.Find("[data-testid='add-box']").ClickAsync();
        }

        cut.Instance.AddBox();
        cut.Render(_ => { });

        await Assert.That(cut.FindAll("[data-testid='box-name']").Count)
            .IsEqualTo(PlanWrapInput.MaxBoxCount);
    }

    [Test]
    public async Task Reapplying_the_unit_already_in_force_leaves_the_plan_alone()
    {
        // The select only raises a change when the value actually moves, so a duplicate or
        // replayed event lands on the no-op path instead — and must not disturb a plan that
        // still describes the form in front of the reader.
        var cut = await RenderWithPlanAsync();

        await cut.Instance.OnUnitChangedAsync();

        await Assert.That(cut.FindAll(Diagram).Count).IsEqualTo(1);
        await Assert.That(cut.FindAll(PlanStale).Count).IsEqualTo(0);
    }

    [Test]
    public async Task Adding_and_removing_boxes_changes_the_row_count()
    {
        var cut = Render<PlanWrap>();

        await Assert.That(cut.FindAll("[data-testid='box-name']").Count).IsEqualTo(1);

        await cut.Find("[data-testid='add-box']").ClickAsync();
        await Assert.That(cut.FindAll("[data-testid='box-name']").Count).IsEqualTo(2);

        await cut.FindAll("[data-testid='remove-box']")[1].ClickAsync();
        await Assert.That(cut.FindAll("[data-testid='box-name']").Count).IsEqualTo(1);
    }

    [Test]
    public async Task Tabbing_forward_off_the_last_remove_button_adds_a_row()
    {
        var cut = Render<PlanWrap>();
        await cut.Find("[data-testid='add-box']").ClickAsync();

        await DeleteWrapper(cut).KeyDownAsync(new KeyboardEventArgs { Key = "Tab" });
        await DeleteWrapper(cut).FocusOutAsync(new FocusEventArgs());

        await Assert.That(cut.FindAll("[data-testid='box-name']").Count).IsEqualTo(3);
    }

    [Test]
    public async Task Shift_tabbing_off_the_last_remove_button_does_not_add_a_row()
    {
        var cut = Render<PlanWrap>();
        await cut.Find("[data-testid='add-box']").ClickAsync();

        await DeleteWrapper(cut).KeyDownAsync(new KeyboardEventArgs { Key = "Tab", ShiftKey = true });
        await DeleteWrapper(cut).FocusOutAsync(new FocusEventArgs());

        await Assert.That(cut.FindAll("[data-testid='box-name']").Count).IsEqualTo(2);
    }

    [Test]
    public async Task Leaving_the_last_remove_button_without_tabbing_does_not_add_a_row()
    {
        var cut = Render<PlanWrap>();
        await cut.Find("[data-testid='add-box']").ClickAsync();

        await DeleteWrapper(cut).FocusOutAsync(new FocusEventArgs());

        await Assert.That(cut.FindAll("[data-testid='box-name']").Count).IsEqualTo(2);
    }

    [Test]
    public async Task Tabbing_off_the_last_remove_button_at_the_box_limit_adds_nothing()
    {
        var cut = Render<PlanWrap>();

        for (int i = 1; i < PlanWrapInput.MaxBoxCount; i++)
        {
            await cut.Find("[data-testid='add-box']").ClickAsync();
        }

        await DeleteWrapper(cut).KeyDownAsync(new KeyboardEventArgs { Key = "Tab" });
        // The keydown renders; a fresh render batch here is what re-attaches bUnit's focusout
        // handler to the wrapper at the full row count.
        cut.Render(_ => { });
        await DeleteWrapper(cut).FocusOutAsync(new FocusEventArgs());

        await Assert.That(cut.FindAll("[data-testid='box-name']").Count)
            .IsEqualTo(PlanWrapInput.MaxBoxCount);
    }

    // Re-found on every use: the keydown handler renders, which replaces the event handler IDs
    // bUnit attached to the wrapper it was found through.
    private static AngleSharp.Dom.IElement DeleteWrapper(IRenderedComponent<PlanWrap> cut) =>
        cut.FindAll("[data-testid='remove-box']").Last().ParentElement!;

    /// <summary>
    /// MudSelect renders an overlay, not a native &lt;select&gt;, so there is nothing for bUnit's
    /// input or change helpers to drive. Asking the component to select the option is the same
    /// call its own menu item makes, and it flows through the page's two-way binding.
    /// </summary>
    private static Task SelectUnitAsync(IRenderedComponent<PlanWrap> cut, LengthUnit unit) =>
        cut.InvokeAsync(() => cut.FindComponent<MudSelect<LengthUnit>>().Instance.SelectOption(unit));
}
