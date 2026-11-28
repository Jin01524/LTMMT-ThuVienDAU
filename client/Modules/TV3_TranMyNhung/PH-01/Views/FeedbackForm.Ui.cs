namespace ThuVienDAU.Circulation.PH01;
public partial class FeedbackForm
{
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"feedback",new Dictionary<string,Control>{{"_txtReaderCode",_txtReaderCode},{"_cboType",_cboType},{"_numTitleId",_numTitleId},{"_numRating",_numRating},{"_txtSubject",_txtSubject},{"_txtContent",_txtContent},{"_btnSubmit",_btnSubmit},{"_txtSearch",_txtSearch},{"_cboFilterType",_cboFilterType},{"_cboFilterStatus",_cboFilterStatus},{"_btnLoad",_btnLoad},{"_grid",_grid},{"_cboProcessStatus",_cboProcessStatus},{"_txtReply",_txtReply},{"_btnProcess",_btnProcess}});
}
