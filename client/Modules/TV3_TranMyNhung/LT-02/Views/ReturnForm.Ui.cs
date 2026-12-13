namespace ThuVienDAU.Circulation.LT02;
public partial class ReturnForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"return",new Dictionary<string,Control>{{"_txtBarcode",_txtBarcode},{"_btnScan",_btnScan},{"_cboOutcome",_cboOutcome},{"_txtNote",_txtNote},{"_btnRemove",_btnRemove},{"_grid",_grid},{"_lblSummary",_lblSummary},{"_btnSubmit",_btnSubmit},{"_btnReset",_btnReset},{"_btnGoViolations",_btnGoViolations}});
}
