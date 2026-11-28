namespace ThuVienDAU.Forms;
public sealed partial class AccountProvisionForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"provision",new Dictionary<string,Control>{{"grid",grid},{"usernameBox",usernameBox},{"passwordBox",passwordBox},{"confirmPasswordBox",confirmPasswordBox},{"roleBox",roleBox},{"readerIdBox",readerIdBox}});
}
