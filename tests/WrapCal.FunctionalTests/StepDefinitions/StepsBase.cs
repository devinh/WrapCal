using System.Globalization;
using Microsoft.Playwright;
using Reqnroll;
using WrapCal.FunctionalTests.Support;

namespace WrapCal.FunctionalTests.StepDefinitions;

/// <summary>Page helpers shared by the step definitions.</summary>
public abstract class StepsBase
{
    /// <summary>
    /// Generous, because the first scenario of a run pays for a WebAssembly boot with a cold file
    /// cache: the runtime, MudBlazor and the app all download before anything is on the page.
    /// </summary>
    protected const int PageTimeout = 60_000;

    protected const string BoxRowSelector = "[data-testid='box-row']";

    protected StepsBase(ScenarioContext scenarioContext)
    {
        Ui = scenarioContext.Get<UiContext>();
        Context = scenarioContext;
    }

    protected UiContext Ui { get; }

    protected ScenarioContext Context { get; }

    protected async Task OpenPlanPageAsync()
    {
        await Ui.Page.GotoAsync(Ui.Url("/"));
        await WaitForAppAsync();
    }

    /// <summary>
    /// Waits for the app to have rendered. The page is a shell of static files until the
    /// WebAssembly runtime boots, so nothing the tests drive exists before this — and it is the
    /// same wait after a reload as after a first navigation.
    /// </summary>
    protected async Task WaitForAppAsync() =>
        await Ui.Page.WaitForFunctionAsync(
            "() => document.querySelector(\"[data-testid='plan-status']\")?.dataset.state === 'current'",
            null,
            new PageWaitForFunctionOptions { Timeout = PageTimeout });

    /// <summary>
    /// Waits for the debounced plan to catch up with the form. There is no Plan button: the page
    /// opens with the defaults planned and every edit re-plans after a short pause. The page
    /// publishes the input revision and the revision it last settled, so a test can wait for the
    /// update its own edits scheduled rather than for an arbitrary sleep.
    /// </summary>
    protected async Task WaitForPlanSettledAsync()
    {
        await Ui.Page.WaitForFunctionAsync(
            """
            () => {
                const status = document.querySelector("[data-testid='plan-status']");
                if (!status) return false;
                return Number(status.dataset.settledRevision) >= Number(status.dataset.inputRevision);
            }
            """,
            null,
            new PageWaitForFunctionOptions { Timeout = PageTimeout });
    }

    /// <summary>
    /// Selects a unit and waits for the converted value to arrive. Changing the unit re-expresses
    /// everything already in the form as a re-render; typing before that lands gets overwritten,
    /// and waiting for the value to change is the same signal on a fast machine or a slow one.
    /// </summary>
    protected async Task SetUnitAsync(string unit)
    {
        string target = unit.StartsWith("in", StringComparison.OrdinalIgnoreCase)
            ? "Inches"
            : "Centimeters";

        ILocator host = Ui.Page.Locator("[data-testid='unit-select']");

        if (await SelectedTextAsync(host) == target)
        {
            return;
        }

        string before = await Ui.Page.Locator("[data-testid='roll-width']").InputValueAsync();

        await PickAsync(host, target);

        await Ui.Page.WaitForFunctionAsync(
            "([selector, previous]) => document.querySelector(selector)?.value !== previous",
            new[] { "[data-testid='roll-width']", before },
            new PageWaitForFunctionOptions { Timeout = 10_000 });
    }

    /// <summary>
    /// A MudSelect is an overlay, not a native &lt;select&gt;: there is nothing for
    /// selectOption to drive, so the control is opened and the option clicked by its label.
    /// </summary>
    protected async Task PickAsync(ILocator host, string label)
    {
        await host.ClickAsync();

        await Ui.Page.GetByRole(AriaRole.Option, new() { Name = label, Exact = true }).ClickAsync();
    }

    /// <summary>
    /// What a MudSelect currently shows. The visible text is rendered in the component's own
    /// markup; the hidden input it keeps carries the same value and is simpler to read.
    /// </summary>
    protected static Task<string> SelectedTextAsync(ILocator host) =>
        host.Locator("input").First.InputValueAsync();

    /// <summary>
    /// Fills a field and then leaves it. Blazor's inputs bind on <c>change</c>, which the browser
    /// only fires on blur, while Playwright's fill dispatches <c>input</c> alone.
    /// </summary>
    protected static async Task FillAndLeaveAsync(ILocator input, string value)
    {
        await input.FillAsync(value);
        await input.PressAsync("Tab");
    }

    protected static string Inv(double value) => value.ToString(CultureInfo.InvariantCulture);
}
