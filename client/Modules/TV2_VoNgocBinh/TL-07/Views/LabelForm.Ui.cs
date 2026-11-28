namespace ThuVienDAU.Catalog;
public sealed partial class LabelForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"labels",new Dictionary<string,Control>{{"grid",grid},{"Status",Status}});
}
