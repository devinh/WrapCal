using MudBlazor;
using WrapCal.Common;

namespace WrapCal.Features.PlanWrap;

public partial class PlanWrap : IDisposable
{
    /// <summary>
    /// How long the form waits after the last change before validating and re-planning. The
    /// fields update as the reader types, so without this every character would run the
    /// planner; with it, the plan follows a pause and a burst of edits costs one plan.
    /// </summary>
    private const int PlanDebounceMilliseconds = 300;

    private readonly PlanWrapInput _input = new();

    private MudForm _form = default!;

    private WrapPlan? _plan;
    private string? _error;
    private RollDirection _rollDirection = RollDirection.Up;

    // Seeded from the form so the first unit switch converts from what the form is actually in.
    private LengthUnit _previousUnit = new PlanWrapInput().InputUnit;

    private CancellationTokenSource? _updateCts;
    private int _inputRevision;
    private int _settledRevision;
    private bool _inputsValid = true;
    private bool _disposed;

    /// <summary>True while an edit has not yet been validated and planned.</summary>
    private bool Pending => _settledRevision < _inputRevision;

    /// <summary>True while the plan on screen does not describe the current form.</summary>
    private bool IsPlanStale => _plan is not null && (Pending || _error is not null || !_inputsValid);

    /// <summary>What the plan-status element tells the functional suite about the page's state.</summary>
    private string PlanState =>
        Pending ? "pending"
        : _error is not null ? "error"
        : !_inputsValid ? "invalid"
        : _plan is not null ? "current"
        : "empty";

    // internal, not private: the button disables at the limit, so a click can never arrive and
    // this guard is only reachable from a test. That is the point — it is the rule, the button is
    // the affordance.
    internal void AddBox()
    {
        if (_input.Boxes.Count >= PlanWrapInput.MaxBoxCount)
        {
            return;
        }

        _input.Boxes.Add(new BoxInput());
        MarkInputChanged();
        StartDebouncedUpdate();
    }

    private void RemoveBox(int index)
    {
        if (_input.Boxes.Count > 1)
        {
            _input.Boxes.RemoveAt(index);
            MarkInputChanged();
            StartDebouncedUpdate();
        }
    }

    /// <summary>
    /// The form changed, so the displayed plan no longer describes it. Keep the plan on screen —
    /// marked stale — and schedule a fresh one rather than clearing it under the reader.
    /// </summary>
    private void OnFieldChanged()
    {
        MarkInputChanged();
        StartDebouncedUpdate();
    }

    private void MarkInputChanged()
    {
        _inputRevision++;
        _error = null;
    }

    private void StartDebouncedUpdate() => _ = DebouncedUpdateAsync();

    /// <summary>
    /// Re-expresses every length when the unit changes, so the roll and boxes stay the same physical
    /// size; rounded to two decimals because an inch is 2.54 cm.
    /// </summary>
    // internal for the same reason: the select only raises a change when the value actually
    // changes, so the no-op path it guards is otherwise unreachable.
    internal Task OnUnitChangedAsync()
    {
        LengthUnit from = _previousUnit;
        LengthUnit to = _input.InputUnit;

        if (from == to)
        {
            return Task.CompletedTask;
        }

        _input.RollWidth = Converted(_input.RollWidth);
        _input.OverlapMargin = Converted(_input.OverlapMargin);

        foreach (BoxInput box in _input.Boxes)
        {
            box.Length = Converted(box.Length);
            box.Width = Converted(box.Width);
            box.Height = Converted(box.Height);
        }

        _previousUnit = to;

        // Any plan on screen is stated in the unit we just left, so it is out of date until the
        // debounced re-plan catches up.
        MarkInputChanged();
        StartDebouncedUpdate();
        return Task.CompletedTask;

        double Converted(double value) =>
            Math.Round(UnitConverter.FromCm(UnitConverter.ToCm(value, from), to), 2);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            // There is no Plan button: the page opens with the defaults planned, and every
            // later edit refreshes it. This runs after the first render so the form exists and
            // the first paint is not blocked.
            await UpdatePlanAsync();
            RenderIfAlive();
        }
    }

    private async Task DebouncedUpdateAsync()
    {
        if (_updateCts is not null)
        {
            await _updateCts.CancelAsync();
        }

        var cts = new CancellationTokenSource();
        _updateCts = cts;

        try
        {
            await Task.Delay(PlanDebounceMilliseconds, cts.Token);

            if (!cts.IsCancellationRequested)
            {
                await UpdatePlanAsync();
                RenderIfAlive();
            }
        }
        catch (OperationCanceledException)
        {
            // A newer edit superseded this update.
        }
        finally
        {
            if (ReferenceEquals(_updateCts, cts))
            {
                _updateCts = null;
            }

            cts.Dispose();
        }
    }

    private async Task UpdatePlanAsync()
    {
        int revision = _inputRevision;

        await _form.ValidateAsync();

        // A newer edit arrived while validation was running; its own debounce will settle it.
        if (revision != _inputRevision)
        {
            return;
        }

        _inputsValid = _form.IsValid;

        if (!_inputsValid)
        {
            // Keep the last valid plan on screen; the view marks it stale. Running the planner
            // on values the form has already rejected would only produce noise.
            _error = null;
            _settledRevision = revision;
            return;
        }

        Result<WrapPlan> result = PlanWrapLogic.Plan(_input.ToBoxes(), _input.ToOptions());

        if (result.IsSuccess)
        {
            _plan = result.Value;
            _error = null;
        }
        else
        {
            // Keep the last plan too: it is still the last thing the reader had, and the view
            // marks it stale beside the error rather than making the page jump.
            _error = result.Error.Message;
        }

        _settledRevision = revision;
    }

    private void RenderIfAlive()
    {
        if (!_disposed)
        {
            StateHasChanged();
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _updateCts?.Cancel();
        _updateCts?.Dispose();
        GC.SuppressFinalize(this);
    }

    // MudBlazor declares Validation as object (it accepts several delegate shapes), so the
    // delegate type has to be supplied here rather than inferred at the call site.
    private Func<double, string> RollWidthValidation => ValidateRollWidth;

    private Func<double, string> OverlapValidation => ValidateOverlapMargin;

    private Func<string, string> NameValidation => ValidateName;

    private Func<double, string> LengthValidation => v => ValidateDimension(v, "Length");

    private Func<double, string> WidthValidation => v => ValidateDimension(v, "Width");

    private Func<double, string> HeightValidation => v => ValidateDimension(v, "Height");

    // Validation funcs return an empty string when the value is acceptable — MudBlazor shows a
    // field's message only when one is produced.

    private static string ValidateRollWidth(double value) =>
        value is < PlanWrapInput.MinRollWidth or > PlanWrapInput.MaxRollWidth
            ? $"Roll Width must be between {PlanWrapInput.MinRollWidth} and {PlanWrapInput.MaxRollWidth}."
            : string.Empty;

    private static string ValidateOverlapMargin(double value) =>
        value is < PlanWrapInput.MinOverlap or > PlanWrapInput.MaxOverlap
            ? $"Overlap Margin must be between {PlanWrapInput.MinOverlap} and {PlanWrapInput.MaxOverlap}."
            : string.Empty;

    private static string ValidateDimension(double value, string label) =>
        value is < PlanWrapInput.MinDimension or > PlanWrapInput.MaxDimension
            ? $"{label} must be between {PlanWrapInput.MinDimension} and {PlanWrapInput.MaxDimension}."
            : string.Empty;

    private static string ValidateName(string? name) =>
        name is not null && name.Trim().Length > PlanWrapInput.MaxNameLength
            ? $"Name must be {PlanWrapInput.MaxNameLength} characters or fewer."
            : string.Empty;
}
