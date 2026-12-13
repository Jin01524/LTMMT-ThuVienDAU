namespace ThuVienDAU.Catalog;
public sealed partial class ProjectForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"projects",new Dictionary<string,Control>{{"searchQuery",searchQuery},{"projectList",projectList},{"members",members},{"files",files},{"major",major},{"course",course},{"newTitleName",newTitleName},{"newTitleType",newTitleType},{"titleSummary",titleSummary},{"Status",Status}});
}
