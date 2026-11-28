namespace ThuVienDAU.Presentation;

public static class UiDialog
{
    public static DialogResult Show(string text,string caption="Thư viện DAU",MessageBoxButtons buttons=MessageBoxButtons.OK,MessageBoxIcon icon=MessageBoxIcon.None)
        =>Show(null,text,caption,buttons,icon);
    public static DialogResult Show(IWin32Window? owner,string text,string caption="Thư viện DAU",MessageBoxButtons buttons=MessageBoxButtons.OK,MessageBoxIcon icon=MessageBoxIcon.None)
    {
        using var dialog=new StyledForm{Text=caption,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=owner is null?FormStartPosition.CenterScreen:FormStartPosition.CenterParent,ShowInTaskbar=false,Padding=UiTheme.Insets(24)};
        var width=UiTheme.Px(520);var textSize=TextRenderer.MeasureText(text,UiTheme.Font(14),new Size(width-UiTheme.Px(48),0),TextFormatFlags.WordBreak);
        var title=Ui.Label(caption,22,true,40);var body=Ui.Label(text,14,false,Math.Min(320,(int)(textSize.Height/UiTheme.ScaleFactor)+24));
        body.ForeColor=icon==MessageBoxIcon.Error?UiTheme.Primary:UiTheme.Text;
        var definitions=buttons switch
        {
            MessageBoxButtons.YesNo=>new[]{("Quay lại",DialogResult.No),("Xác nhận",DialogResult.Yes)},
            MessageBoxButtons.OKCancel=>[("Hủy",DialogResult.Cancel),("Đồng ý",DialogResult.OK)],
            MessageBoxButtons.YesNoCancel=>[("Hủy",DialogResult.Cancel),("Không",DialogResult.No),("Đồng ý",DialogResult.Yes)],
            MessageBoxButtons.RetryCancel=>[("Hủy",DialogResult.Cancel),("Thử lại",DialogResult.Retry)],
            MessageBoxButtons.AbortRetryIgnore=>[("Dừng",DialogResult.Abort),("Bỏ qua",DialogResult.Ignore),("Thử lại",DialogResult.Retry)],
            _=>[("Đóng",DialogResult.OK)]
        };
        var actions=new List<Button>();
        for(int i=0;i<definitions.Length;i++)
        {
            var (label,result)=definitions[i];var button=Ui.Button(label,()=>{dialog.DialogResult=result;dialog.Close();},i==definitions.Length-1);button.DialogResult=result;actions.Add(button);
        }
        var stack=Ui.Stack(title,body,Ui.Actions(actions.ToArray()));stack.Dock=DockStyle.Fill;dialog.Controls.Add(stack);
        dialog.ClientSize=new Size(width,UiTheme.Px(24+40+16+16+44+24)+body.Height);
        dialog.AcceptButton=actions[^1];dialog.CancelButton=actions[0];
        return owner is null?dialog.ShowDialog():dialog.ShowDialog(owner);
    }
}
