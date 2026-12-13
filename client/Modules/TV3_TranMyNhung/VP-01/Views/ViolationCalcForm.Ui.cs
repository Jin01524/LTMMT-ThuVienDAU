namespace ThuVienDAU.Circulation.VP01;
public sealed partial class ViolationCalcForm
{
    internal event Action<int>? StepChanged;
    internal event Action? SelectionStateChanged;
    public int UiStep => _uiStep;
    internal bool HasSelection => SelectedCandidate is not null;
    internal void RequestStep(int step)
    {
        _uiStep = step is 2 && SelectedCandidate is not null ? 2 : 1;
        StepChanged?.Invoke(_uiStep);
    }
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this, "violations", new Dictionary<string, Control>
    {
        { "keyword", keyword },
        { "grid", grid },
        { "historyKeyword", historyKeyword },
        { "historyStatusFilter", historyStatusFilter },
        { "historySearch", historySearch },
        { "historyGrid", historyGrid },
        { "selectedSummary", selectedSummary },
        { "method", method },
        { "price", price },
        { "amount", amount },
        { "basis", basis },
        { "save", save }
    });
}
