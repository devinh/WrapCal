using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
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

    // One per row, so a newly added row's name can be focused after it renders. Indexed by row
    // rather than keyed by BoxInput because the markup addresses rows by index.
    private readonly MudTextField<string>?[] _nameFields =
        new MudTextField<string>?[PlanWrapInput.MaxBoxCount];

    // The length fields, so a stray character filtered out of the text can be pushed back into
    // the component that is still showing it — see FilterFieldAsync.
    private MudTextField<string>? _rollWidthField;
    private MudTextField<string>? _overlapField;
    private readonly MudTextField<string>?[] _widthFields =
        new MudTextField<string>?[PlanWrapInput.MaxBoxCount];
    private readonly MudTextField<string>?[] _lengthFields =
        new MudTextField<string>?[PlanWrapInput.MaxBoxCount];
    private readonly MudTextField<string>?[] _heightFields =
        new MudTextField<string>?[PlanWrapInput.MaxBoxCount];

    private int? _focusNameIndex;
    private bool _tabbingForwardFromLastDelete;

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
        _focusNameIndex = _input.Boxes.Count - 1;
    }

    /// <summary>
    /// Tabbing off the last row's delete button continues the form with a new row, so a whole
    /// list can be typed without reaching for the mouse. The row is added on the focusout that
    /// follows a forward Tab rather than on the keydown, so the browser's own focus move has
    /// already happened and cannot take focus back off the new row's name field.
    /// </summary>
    private void OnDeleteKeyDown(int index, KeyboardEventArgs args)
    {
        _tabbingForwardFromLastDelete =
            index == _input.Boxes.Count - 1 && args.Key == "Tab" && !args.ShiftKey;
    }

    private void OnDeleteFocusOut(int index)
    {
        if (!_tabbingForwardFromLastDelete)
        {
            return;
        }

        _tabbingForwardFromLastDelete = false;

        if (index == _input.Boxes.Count - 1)
        {
            AddBox();
        }
    }

    private void RemoveBox(int index)
    {
        if (_input.Boxes.Count > 1)
        {
            _input.Boxes.RemoveAt(index);
            _tabbingForwardFromLastDelete = false;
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
    /// Re-expresses every length when the unit changes, so the roll and boxes stay the same
    /// physical size. Each converted value lands on the nearest mark its new unit can show —
    /// 1/8 in or 1 mm — so a switch does not grow the size and switching back restores it.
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
        _input.RollWidthText = LengthFormat.FormatInput(_input.RollWidth, to);

        _input.OverlapMargin = Converted(_input.OverlapMargin);
        _input.OverlapMarginText = LengthFormat.FormatInput(_input.OverlapMargin, to);

        foreach (BoxInput box in _input.Boxes)
        {
            box.Length = Converted(box.Length);
            box.LengthText = LengthFormat.FormatInput(box.Length, to);

            box.Width = Converted(box.Width);
            box.WidthText = LengthFormat.FormatInput(box.Width, to);

            box.Height = Converted(box.Height);
            box.HeightText = LengthFormat.FormatInput(box.Height, to);
        }

        _previousUnit = to;

        // Any plan on screen is stated in the unit we just left, so it is out of date until the
        // debounced re-plan catches up.
        MarkInputChanged();
        StartDebouncedUpdate();
        return Task.CompletedTask;

        double Converted(double value)
        {
            double converted = UnitConverter.FromCm(UnitConverter.ToCm(value, from), to);

            return LengthFormat.RoundToNearest(converted, to);
        }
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

        if (_focusNameIndex is { } focusIndex)
        {
            _focusNameIndex = null;

            if (focusIndex >= 0 && focusIndex < _nameFields.Length
                && _nameFields[focusIndex] is { } nameField)
            {
                try
                {
                    await nameField.FocusAsync();
                }
                catch (JSException ex)
                {
                    JsInteropLog.Failure("focusNameField", ex);
                }
                catch (OperationCanceledException ex)
                {
                    JsInteropLog.Failure("focusNameField", ex);
                }
            }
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

    private async Task OnRollWidthChangedAsync(string? typed)
    {
        if (!await FilterFieldAsync(
                typed, _input.RollWidthText, _rollWidthField, text => _input.RollWidthText = text))
        {
            return;
        }

        _input.RollWidth = ParseOrKeep(_input.RollWidthText, _input.RollWidth);
        OnFieldChanged();
    }

    private async Task OnOverlapChangedAsync(string? typed)
    {
        if (!await FilterFieldAsync(
                typed,
                _input.OverlapMarginText,
                _overlapField,
                text => _input.OverlapMarginText = text))
        {
            return;
        }

        _input.OverlapMargin = ParseOrKeep(_input.OverlapMarginText, _input.OverlapMargin);
        OnFieldChanged();
    }

    private async Task OnBoxLengthChangedAsync(int index, BoxInput box, string? typed)
    {
        if (!await FilterFieldAsync(
                typed, box.LengthText, _lengthFields[index], text => box.LengthText = text))
        {
            return;
        }

        box.Length = ParseOrKeep(box.LengthText, box.Length);
        OnFieldChanged();
    }

    private async Task OnBoxWidthChangedAsync(int index, BoxInput box, string? typed)
    {
        if (!await FilterFieldAsync(
                typed, box.WidthText, _widthFields[index], text => box.WidthText = text))
        {
            return;
        }

        box.Width = ParseOrKeep(box.WidthText, box.Width);
        OnFieldChanged();
    }

    private async Task OnBoxHeightChangedAsync(int index, BoxInput box, string? typed)
    {
        if (!await FilterFieldAsync(
                typed, box.HeightText, _heightFields[index], text => box.HeightText = text))
        {
            return;
        }

        box.Height = ParseOrKeep(box.HeightText, box.Height);
        OnFieldChanged();
    }

    /// <summary>
    /// Strips disallowed characters from a length field and pushes the cleaned text back into the
    /// component when anything was removed. A focused MudTextField keeps the reader's in-progress
    /// text unless its Value parameter actually changes, and filtering "30`" back to "30" leaves
    /// the value equal to what was already rendered — so without SetTextAsync the stray character
    /// stayed on screen until the next edit changed the value. Returns false when the cleaned text
    /// is the same as the field already held, so a rejected character alone neither marks the plan
    /// stale nor rebuilds it. SetTextAsync re-enters the setter with the cleaned text; by then the
    /// property holds it, so that echo takes this same early return.
    /// </summary>
    private static async Task<bool> FilterFieldAsync(
        string? typed,
        string? previous,
        MudTextField<string>? field,
        Action<string> assign)
    {
        string filtered = LengthFormat.FilterInput(typed);
        bool changed = filtered != previous;

        if (filtered != typed)
        {
            if (changed)
            {
                assign(filtered);
            }

            if (field is not null)
            {
                await field.SetTextAsync(filtered);
            }
        }
        else if (changed)
        {
            assign(filtered);
        }

        return changed;
    }

    // Leaving a field shows the value in its canonical form — a fraction in inches, millimeters
    // in centimeters — so a typed "0.075" is visibly the 1/8, or "22.86" the 22.9, the plan is
    // using. Invalid text is left alone so the validation message beside it still makes sense.
    private void NormalizeRollWidth() =>
        Normalize(_input.RollWidthText, _input.InputUnit, value =>
        {
            _input.RollWidth = value;
            _input.RollWidthText = LengthFormat.FormatInput(value, _input.InputUnit);
        });

    private void NormalizeOverlap() =>
        Normalize(_input.OverlapMarginText, _input.InputUnit, value =>
        {
            _input.OverlapMargin = value;
            _input.OverlapMarginText = LengthFormat.FormatInput(value, _input.InputUnit);
        });

    private void NormalizeBoxLength(BoxInput box) =>
        Normalize(box.LengthText, _input.InputUnit, value =>
        {
            box.Length = value;
            box.LengthText = LengthFormat.FormatInput(value, _input.InputUnit);
        });

    private void NormalizeBoxWidth(BoxInput box) =>
        Normalize(box.WidthText, _input.InputUnit, value =>
        {
            box.Width = value;
            box.WidthText = LengthFormat.FormatInput(value, _input.InputUnit);
        });

    private void NormalizeBoxHeight(BoxInput box) =>
        Normalize(box.HeightText, _input.InputUnit, value =>
        {
            box.Height = value;
            box.HeightText = LengthFormat.FormatInput(value, _input.InputUnit);
        });

    private void Normalize(string text, LengthUnit unit, Action<double> assign)
    {
        if (LengthFormat.TryParse(text, unit, out double value))
        {
            assign(value);
        }
    }

    private double ParseOrKeep(string? text, double previous) =>
        LengthFormat.TryParse(text, _input.InputUnit, out double value) ? value : previous;

    // MudBlazor declares Validation as object (it accepts several delegate shapes), so the
    // delegate type has to be supplied here rather than inferred at the call site.
    private Func<string, string> RollWidthValidation => ValidateRollWidth;

    private Func<string, string> OverlapValidation => ValidateOverlapMargin;

    private Func<string, string> NameValidation => ValidateName;

    private Func<string, string> LengthValidation => text => ValidateDimension(text, "Length");

    private Func<string, string> WidthValidation => text => ValidateDimension(text, "Width");

    private Func<string, string> HeightValidation => text => ValidateDimension(text, "Height");

    // Validation funcs return an empty string when the value is acceptable — MudBlazor shows a
    // field's message only when one is produced.

    private string ValidateRollWidth(string? text) =>
        ValidateLength(text, PlanWrapInput.MinRollWidth, PlanWrapInput.MaxRollWidth, "Roll Width");

    private string ValidateOverlapMargin(string? text) =>
        ValidateLength(text, PlanWrapInput.MinOverlap, PlanWrapInput.MaxOverlap, "Overlap Margin");

    private string ValidateDimension(string? text, string label) =>
        ValidateLength(text, PlanWrapInput.MinDimension, PlanWrapInput.MaxDimension, label);

    private string ValidateLength(string? text, double min, double max, string label)
    {
        if (!LengthFormat.TryParse(text, _input.InputUnit, out double value))
        {
            return _input.InputUnit == LengthUnit.Inches
                ? $"{label} must be a number or a fraction, such as 4 1/8."
                : $"{label} must be a number.";
        }

        return value < min || value > max
            ? $"{label} must be between {min} and {max}."
            : string.Empty;
    }

    private static string ValidateName(string? name) =>
        name is not null && name.Trim().Length > PlanWrapInput.MaxNameLength
            ? $"Name must be {PlanWrapInput.MaxNameLength} characters or fewer."
            : string.Empty;
}
