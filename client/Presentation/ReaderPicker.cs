using ThuVienDAU.Models;
using ThuVienDAU.Services;

namespace ThuVienDAU.Presentation;

internal sealed class ReaderPicker : StyledForm
{
    private readonly ReaderDirectoryService service=new(new TcpCommandClient());
    private readonly string session;
    private readonly TextBox query=new(){MaxLength=100};
    private readonly DataGridView grid=new(){ReadOnly=true,AllowUserToAddRows=false,AutoGenerateColumns=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
    private readonly UiGridPager pager;
    public ReaderProfile? Selection{get;private set;}
    public ReaderPicker(string session)
    {
        this.session=session;Text="Chọn hồ sơ độc giả";ClientSize=UiTheme.Size(850,570);Padding=UiTheme.Insets(20);StartPosition=FormStartPosition.CenterParent;
        pager=UiGridPager.Attach(grid);
        foreach(var (property,title) in new[]{("SchoolId","Mã trường"),("Name","Họ tên"),("ReaderType","Đối tượng"),("Faculty","Khoa"),("Major","Ngành")})grid.Columns.Add(new DataGridViewTextBoxColumn{DataPropertyName=property,HeaderText=title});
        var find=Ui.AsyncButton("Tìm kiếm",Find);var choose=Ui.Button("Chọn hồ sơ",()=>{if(grid.CurrentRow?.DataBoundItem is ReaderProfile value){Selection=value;DialogResult=DialogResult.OK;}} ,true);
        var cancel=Ui.Button("Hủy",()=>{DialogResult=DialogResult.Cancel;Close();});cancel.DialogResult=DialogResult.Cancel;
        query.KeyDown+=async(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await Find();}};grid.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0)choose.PerformClick();};
        Shown+=async(_, _)=>await Find();
        Ui.Page(this,"",Ui.Stack(new UiInputRow(Ui.Field("Mã trường hoặc họ tên (để trống để xem tất cả)",query),find),Ui.Card("Kết quả tìm",Ui.Grid(grid,280))),Ui.Footer("",cancel,choose));
        AcceptButton=choose;CancelButton=cancel;
    }
    private async Task Find()
    {
        if(query.Text.Trim().Length==1){UiDialog.Show(this,"Nhập ít nhất 2 ký tự để tìm độc giả, hoặc để trống để xem danh sách.");return;}
        try{pager.SetItems(await service.SearchAsync(session,query.Text));}
        catch(Exception ex) when(ex is IOException or InvalidOperationException or System.Net.Sockets.SocketException or OperationCanceledException or System.Text.Json.JsonException){if(!IsDisposed)UiDialog.Show(this,ex.Message,"Tìm hồ sơ",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
}
