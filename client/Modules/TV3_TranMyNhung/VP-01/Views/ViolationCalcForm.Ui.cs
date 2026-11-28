namespace ThuVienDAU.Circulation.VP01;
public sealed partial class ViolationCalcForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"violations",new Dictionary<string,Control>{{"keyword",keyword},{"grid",grid},{"method",method},{"price",price},{"amount",amount},{"basis",basis},{"save",save}});
}
