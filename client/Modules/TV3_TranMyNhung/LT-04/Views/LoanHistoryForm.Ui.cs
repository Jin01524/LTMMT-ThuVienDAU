namespace ThuVienDAU.Circulation.LT04;
public partial class LoanHistoryForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"history",new Dictionary<string,Control>{{"_txtKeyword",_txtKeyword},{"_cboStatus",_cboStatus},{"_chkDate",_chkDate},{"_dtFrom",_dtFrom},{"_dtTo",_dtTo},{"_btnSearch",_btnSearch},{"_grid",_grid},{"_lblStats",_lblStats}});
}
