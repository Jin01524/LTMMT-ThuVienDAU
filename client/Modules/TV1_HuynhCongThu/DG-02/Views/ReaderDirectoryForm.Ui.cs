namespace ThuVienDAU.Forms;
public sealed partial class ReaderDirectoryForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"readers",new Dictionary<string,Control>{{"searchBox",searchBox},{"grid",grid},{"reasonBox",reasonBox},{"blockButton",blockButton},{"unblockButton",unblockButton}});
}
