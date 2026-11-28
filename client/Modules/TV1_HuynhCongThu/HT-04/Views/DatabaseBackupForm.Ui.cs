namespace ThuVienDAU.Forms;
public sealed partial class DatabaseBackupForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"backup",new Dictionary<string,Control>{{"backupsList",backupsList},{"summary",summary},{"createButton",createButton},{"restoreButton",restoreButton}});
}
