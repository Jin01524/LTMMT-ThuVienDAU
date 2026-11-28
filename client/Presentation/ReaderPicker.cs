using ThuVienDAU.Models;
using ThuVienDAU.Services;

namespace ThuVienDAU.Presentation;

internal sealed class ReaderPicker : StyledForm
{
    private readonly ReaderDirectoryService service=new(new TcpCommandClient());
    private readonly string session;
    private readonly TextBox query=new(){MaxLength=100};
    private readonly DataGridView grid=new(){ReadOnly=true,AllowUserToAddRows=false,AutoGenerateColumns=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
    public ReaderProfile? Selection{get;private set;}
    public ReaderPicker(string session)
    {
        this.session=session;Text="Chọn hồ sơ độc giả";ClientSize=UiTheme.Size(850,570);Padding=UiTheme.Insets(20);StartPosition=FormStartPosition.CenterParent;
        foreach(var (property,title) in new[]{("SchoolId","Mã trường"),("Name","Họ tên"),("ReaderType","Đối tượng"),("Faculty","Khoa"),("Major","Ngành")})grid.Columns.Add(new DataGridViewTextBoxColumn{DataPropertyName=property,HeaderText=title});
        var find=Ui.AsyncButton("Tìm độc giả",Find);var choose=Ui.Button("Chọn hồ sơ",()=>{if(grid.CurrentRow?.DataBoundItem is ReaderProfile value){Selection=value;DialogResult=DialogResult.OK;}} ,true);
        query.KeyDown+=async(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await Find();}};grid.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0)choose.PerformClick();};
        Ui.Page(this,"Chọn từ hồ sơ trường đã nhập; không cần nhớ mã ID cơ sở dữ liệu.",Ui.Stack(new UiInputRow(Ui.Field("Mã trường hoặc họ tên (ít nhất 2 ký tự)",query),find),Ui.Card("Kết quả tìm",Ui.Grid(grid,300))),Ui.Footer("Kiểm tra đúng mã trường và họ tên.",choose));
    }
    private async Task Find()
    {
        if(query.Text.Trim().Length<2){UiDialog.Show(this,"Nhập ít nhất 2 ký tự để tìm độc giả.");return;}
        try{grid.DataSource=(await service.SearchAsync(session,query.Text)).ToList();}
        catch(Exception ex) when(ex is IOException or InvalidOperationException or System.Net.Sockets.SocketException or OperationCanceledException or System.Text.Json.JsonException){if(!IsDisposed)UiDialog.Show(this,ex.Message,"Tìm hồ sơ",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
}
