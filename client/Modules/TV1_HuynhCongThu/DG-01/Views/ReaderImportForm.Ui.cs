namespace ThuVienDAU.Forms;
public sealed partial class ReaderImportForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"import",new Dictionary<string,Control>{{"grid",grid},{"summary",summary}});
}
