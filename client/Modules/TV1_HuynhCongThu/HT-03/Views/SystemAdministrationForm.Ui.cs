namespace ThuVienDAU.Forms;
public sealed partial class SystemAdministrationForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"settings",new Dictionary<string,Control>{{"configurationText",configurationText},{"pendingList",pendingList},{"auditGrid",auditGrid},{"fromPicker",fromPicker},{"toPicker",toPicker},{"holidayContent",holidayContent},{"openingHoursContent",openingHoursContent},{"borrowRulesContent",borrowRulesContent}});
}
