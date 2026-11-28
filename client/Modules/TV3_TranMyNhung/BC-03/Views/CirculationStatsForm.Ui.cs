namespace ThuVienDAU.Circulation.BC03;
public partial class CirculationStatsForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"circulation-report",new Dictionary<string,Control>{{"_dtFrom",_dtFrom},{"_dtTo",_dtTo},{"_btnLoad",_btnLoad},{"_lblViewerRole",_lblViewerRole},{"_lblCardCirculation",_lblCardCirculation},{"_lblCardOverdueRoom",_lblCardOverdueRoom},{"_lblCardFinance",_lblCardFinance},{"_grid",_grid}});
}
