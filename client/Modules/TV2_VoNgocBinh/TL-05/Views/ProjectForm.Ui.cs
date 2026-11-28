namespace ThuVienDAU.Catalog;
public sealed partial class ProjectForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"projects",new Dictionary<string,Control>{{"members",members},{"files",files},{"major",major},{"course",course},{"Status",Status}});
}
