namespace ThuVienDAU.Catalog;
public sealed partial class StockReportForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"stock-report",new Dictionary<string,Control>{{"grid",grid},{"from",from},{"to",to},{"ddc",ddc},{"type",type},{"Status",Status}});
}
