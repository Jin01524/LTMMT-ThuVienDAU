namespace ThuVienDAU.Circulation.PD01;
public partial class ReadingRoomForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"room",new Dictionary<string,Control>{{"_txtCardCode",_txtCardCode},{"_txtLocker",_txtLocker},{"_txtNote",_txtNote},{"_btnScan",_btnScan},{"_chkOnlyInside",_chkOnlyInside},{"_btnRefresh",_btnRefresh},{"_grid",_grid},{"_lblRule",_lblRule}});
}
