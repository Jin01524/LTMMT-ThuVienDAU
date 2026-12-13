namespace ThuVienDAU.Circulation.VP03;
public partial class VoidViolationForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"void-violation",new Dictionary<string,Control>{{"_txtKeyword",_txtKeyword},{"_cboStatusFilter",_cboStatusFilter},{"_chkShowVoided",_chkShowVoided},{"_btnSearch",_btnSearch},{"_grid",_grid},{"_txtReason",_txtReason},{"_btnVoid",_btnVoid}});
}
