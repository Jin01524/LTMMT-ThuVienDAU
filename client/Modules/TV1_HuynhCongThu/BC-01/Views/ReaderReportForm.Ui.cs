namespace ThuVienDAU.Forms;
public sealed partial class ReaderReportForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"reader-report",new Dictionary<string,Control>{{"typeBox",typeBox},{"facultyBox",facultyBox},{"majorBox",majorBox},{"fromPicker",fromPicker},{"toPicker",toPicker},{"summaryLabel",summaryLabel},{"groupsGrid",groupsGrid},{"readersGrid",readersGrid},{"activityGrid",activityGrid}});
}
