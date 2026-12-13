namespace ThuVienDAU.Circulation.LT03;
public sealed partial class RenewForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"renew",new Dictionary<string,Control>{{"keyword",keyword},{"grid",grid},{"limitHint",limitHint},{"newDue",newDue},{"reason",reason},{"confirmed",confirmed},{"save",save}});
}
