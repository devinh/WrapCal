using Microsoft.Playwright;
using Reqnroll;

namespace WrapCal.FunctionalTests.StepDefinitions;

[Binding]
public sealed class FormSteps : StepsBase
{
    private const string InputRevisionKey = "inputRevision";

    private int _rowsFilled;

    public FormSteps(ScenarioContext scenarioContext)
        : base(scenarioContext)
    {
    }

    [Given("the plan page")]
    public async Task GivenThePlanPageAsync() => await OpenPlanPageAsync();

    [Then("the roll width field should have focus")]
    public async Task ThenTheRollWidthFieldShouldHaveFocusAsync()
    {
        await Ui.Page.WaitForFunctionAsync(
            "() => document.activeElement === document.querySelector(\"[data-testid='roll-width']\")",
            null,
            new PageWaitForFunctionOptions { Timeout = 10_000 });
    }

    [Given("a roll {double} {word} wide with an overlap of {double}")]
    public async Task GivenARollAsync(double rollWidth, string unit, double overlap)
    {
        await OpenPlanPageAsync();
        await SetUnitAsync(unit);

        await FillAndLeaveAsync(Ui.Page.Locator("[data-testid='roll-width']"), Inv(rollWidth));
        await FillAndLeaveAsync(Ui.Page.Locator("[data-testid='overlap-margin']"), Inv(overlap));
    }

    [Given("a box {string} measuring {double} by {double} by {double}")]
    public async Task GivenABoxAsync(string name, double length, double width, double height)
    {
        ILocator row = await NextBoxRowAsync();

        await FillAndLeaveAsync(row.Locator("[data-testid='box-name']"), name);
        await FillAndLeaveAsync(row.Locator("[data-testid='box-length']"), Inv(length));
        await FillAndLeaveAsync(row.Locator("[data-testid='box-width']"), Inv(width));
        await FillAndLeaveAsync(row.Locator("[data-testid='box-height']"), Inv(height));
    }

    [Given("{int} identical boxes measuring {double} by {double} by {double}")]
    public async Task GivenIdenticalBoxesAsync(
        int count, double length, double width, double height)
    {
        // Long plans are what the diagram has to cope with; spelling out a dozen near-identical
        // rows would bury the point of the scenario.
        for (int i = 1; i <= count; i++)
        {
            await GivenABoxAsync($"Box {i}", length, width, height);
        }
    }

    [When("I add {int} boxes measuring {double} by {double} by {double}")]
    public async Task WhenIAddBoxesAsync(int count, double length, double width, double height)
    {
        for (int i = 1; i <= count; i++)
        {
            await GivenABoxAsync($"Extra {i}", length, width, height);
        }
    }

    [When("I remove the last box")]
    public async Task WhenIRemoveTheLastBoxAsync()
    {
        ILocator rows = Ui.Page.Locator(BoxRowSelector);
        int before = await rows.CountAsync();

        await Ui.Page.Locator("[data-testid='remove-box']").Nth(before - 1).ClickAsync();

        await Ui.Page.WaitForFunctionAsync(
            $"() => document.querySelectorAll(\"{BoxRowSelector}\").length < {before}",
            null,
            new PageWaitForFunctionOptions { Timeout = 10_000 });

        _rowsFilled--;
    }

    [When("I type {string} into the box length")]
    public async Task WhenITypeIntoTheBoxLengthAsync(string text)
    {
        ILocator input = Ui.Page.Locator(BoxRowSelector).First.Locator("[data-testid='box-length']");

        await input.FillAsync(string.Empty);
        await input.PressSequentiallyAsync(text);
    }

    [Then("the box length field should read {string}")]
    public async Task ThenTheBoxLengthFieldShouldReadAsync(string expected)
    {
        await Ui.Page.WaitForFunctionAsync(
            "expected => document.querySelector(\"[data-testid='box-row'] [data-testid='box-length']\")?.value === expected",
            expected,
            new PageWaitForFunctionOptions { Timeout = 10_000 });
    }

    [When("I type {string} at the end of the box length")]
    public async Task WhenITypeAtTheEndOfTheBoxLengthAsync(string text)
    {
        ILocator input = Ui.Page.Locator(BoxRowSelector).First.Locator("[data-testid='box-length']");

        await input.FocusAsync();
        await input.PressAsync("End");
        await input.PressSequentiallyAsync(text);
    }

    [When("I note the plan's input revision")]
    public async Task WhenINoteThePlansInputRevisionAsync()
    {
        string revision = await Ui.Page.Locator("[data-testid='plan-status']")
            .GetAttributeAsync("data-input-revision") ?? string.Empty;

        Context.Set(revision, InputRevisionKey);
    }

    [Then("the plan's input revision should be unchanged")]
    public async Task ThenThePlansInputRevisionShouldBeUnchangedAsync()
    {
        string before = Context.Get<string>(InputRevisionKey);
        string after = await Ui.Page.Locator("[data-testid='plan-status']")
            .GetAttributeAsync("data-input-revision") ?? string.Empty;

        await Assert.That(after).IsEqualTo(before);
    }

    [When("I type {string} into the roll width")]
    public async Task WhenITypeIntoTheRollWidthAsync(string text)
    {
        ILocator input = Ui.Page.Locator("[data-testid='roll-width']");

        await input.FocusAsync();
        await input.PressAsync("End");
        await input.PressSequentiallyAsync(text);
    }

    [Then("the roll width field should read {string}")]
    public async Task ThenTheRollWidthFieldShouldReadAsync(string expected) =>
        await Ui.Page.WaitForFunctionAsync(
            "expected => document.querySelector(\"[data-testid='roll-width']\")?.value === expected",
            expected,
            new PageWaitForFunctionOptions { Timeout = 10_000 });

    [When("I add a box")]
    public async Task WhenIAddABoxAsync()
    {
        int before = await Ui.Page.Locator(BoxRowSelector).CountAsync();

        await Ui.Page.Locator("[data-testid='add-box']").ClickAsync();

        await Ui.Page.WaitForFunctionAsync(
            $"() => document.querySelectorAll(\"{BoxRowSelector}\").length > {before}",
            null,
            new PageWaitForFunctionOptions { Timeout = 10_000 });
    }

    [Then("the plan page should have {int} box rows")]
    public async Task ThenThePlanPageShouldHaveBoxRowsAsync(int expected) =>
        await Ui.Page.WaitForFunctionAsync(
            "expected => document.querySelectorAll(\"[data-testid='box-row']\").length === expected",
            expected,
            new PageWaitForFunctionOptions { Timeout = 10_000 });

    [Then("the new box's name field should have focus")]
    public async Task ThenTheNewBoxsNameFieldShouldHaveFocusAsync() =>
        await Ui.Page.WaitForFunctionAsync(
            """
            () => {
                const names = document.querySelectorAll(
                    "[data-testid='box-row'] [data-testid='box-name']");
                const last = names[names.length - 1];
                return last !== undefined && document.activeElement === last;
            }
            """,
            null,
            new PageWaitForFunctionOptions { Timeout = 10_000 });

    [When("I tab from the last box's remove button")]
    public async Task WhenITabFromTheLastBoxsRemoveButtonAsync()
    {
        await Ui.Page.Locator("[data-testid='remove-box']").Last.FocusAsync();
        await Ui.Page.Keyboard.PressAsync("Tab");
    }

    [When("I shift-tab from the last box's remove button")]
    public async Task WhenIShiftTabFromTheLastBoxsRemoveButtonAsync()
    {
        await Ui.Page.Locator("[data-testid='remove-box']").Last.FocusAsync();
        await Ui.Page.Keyboard.PressAsync("Shift+Tab");
    }

    [When("I focus the last box's remove button and click the first box's name field")]
    public async Task WhenIFocusRemoveAndClickTheFirstBoxNameAsync()
    {
        await Ui.Page.Locator("[data-testid='remove-box']").Last.FocusAsync();
        await Ui.Page.Locator(BoxRowSelector).First.Locator("[data-testid='box-name']").ClickAsync();
    }

    [Then("the first box's name field should have focus")]
    public async Task ThenTheFirstBoxsNameFieldShouldHaveFocusAsync() =>
        await Ui.Page.WaitForFunctionAsync(
            "() => document.activeElement === document.querySelector(\"[data-testid='box-row'] [data-testid='box-name']\")",
            null,
            new PageWaitForFunctionOptions { Timeout = 10_000 });

    [Then("the last box's height field should have focus")]
    public async Task ThenTheLastBoxsHeightFieldShouldHaveFocusAsync() =>
        await Ui.Page.WaitForFunctionAsync(
            """
            () => {
                const heights = document.querySelectorAll(
                    "[data-testid='box-row'] [data-testid='box-height']");
                const last = heights[heights.length - 1];
                return last !== undefined && document.activeElement === last;
            }
            """,
            null,
            new PageWaitForFunctionOptions { Timeout = 10_000 });

    [When("I set the roll orientation to {word}")]
    public async Task WhenISetTheRollOrientationAsync(string direction)
    {
        bool horizontal = direction is "Left" or "Right";

        // Selected by label: the option values are the enum names (Down, Up, ...), which read
        // badly in a feature file.
        await PickAsync(Ui.Page.Locator("[data-testid='roll-direction']"), direction);

        // Changing direction re-keys the scroller, detaching the old drawing for a moment. Waiting
        // for the new scroller means the next step measures the drawing it means to; reading a
        // bounding box in between comes back null.
        await Ui.Page.WaitForFunctionAsync(
            """
            (horizontal) => {
                const scroller = document.querySelector('.diagram-scroller');
                return scroller !== null
                    && scroller.classList.contains('is-horizontal') === horizontal;
            }
            """,
            horizontal,
            new PageWaitForFunctionOptions { Timeout = 10_000 });
    }

    /// <summary>
    /// Returns the next box row, clicking Add box when needed. The row only appears after a
    /// render, and re-checking the count immediately used to add a row per retry.
    /// </summary>
    private async Task<ILocator> NextBoxRowAsync()
    {
        ILocator rows = Ui.Page.Locator(BoxRowSelector);
        int before = await rows.CountAsync();

        if (before <= _rowsFilled)
        {
            await Ui.Page.Locator("[data-testid='add-box']").ClickAsync();

            await Ui.Page.WaitForFunctionAsync(
                $"() => document.querySelectorAll(\"{BoxRowSelector}\").length > {before}",
                null,
                new PageWaitForFunctionOptions { Timeout = 10_000 });
        }

        return rows.Nth(_rowsFilled++);
    }
}
