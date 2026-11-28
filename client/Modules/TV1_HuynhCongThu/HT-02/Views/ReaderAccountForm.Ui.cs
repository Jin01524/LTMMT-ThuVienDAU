namespace ThuVienDAU.Forms;
public sealed partial class ReaderAccountForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"reader-accounts",new Dictionary<string,Control>{{"grid",grid}});
}
