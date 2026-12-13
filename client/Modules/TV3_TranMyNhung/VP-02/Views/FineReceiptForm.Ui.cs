namespace ThuVienDAU.Circulation.VP02;
public partial class FineReceiptForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"collection",new Dictionary<string,Control>{{"_txtKeyword",_txtKeyword},{"_cboStatusFilter",_cboStatusFilter},{"_btnSearch",_btnSearch},{"_grid",_grid},{"_cboMethod",_cboMethod},{"_txtNote",_txtNote},{"_lblTotal",_lblTotal},{"_btnCollect",_btnCollect}});
}
