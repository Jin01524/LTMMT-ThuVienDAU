namespace ThuVienDAU.Catalog;
public sealed partial class DisposalForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"disposal",new Dictionary<string,Control>{{"grid",grid},{"search",search},{"Status",Status}});
}
