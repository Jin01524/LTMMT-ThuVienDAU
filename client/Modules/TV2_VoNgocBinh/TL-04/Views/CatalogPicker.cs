using System.Net.Sockets;
using System.Text.Json;
namespace ThuVienDAU.Catalog;
internal sealed class CatalogPicker<T> : StyledForm where T : class
{
    private readonly DataGridView grid=new() { Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AutoGenerateColumns=false,MultiSelect=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill };
    private readonly TextBox search=new() { Width=290,MaxLength=100,PlaceholderText="Nhập mã hoặc tên để tìm" };
    private readonly Button choose=new(){Text="Chọn",AutoSize=true};
    private readonly FlowLayoutPanel bar=new(){Dock=DockStyle.Top,Height=50,Padding=new Padding(8)};
    private readonly string session,command;private readonly UiGridPager pager;private bool busy;
    public T? Selection { get;private set; }
    public CatalogPicker(string session,string command,string title,params (string Property,string Label)[] columns)
    {
        this.session=session;this.command=command;Text=title;Size=new Size(880,540);StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10);
        pager=UiGridPager.Attach(grid,300);
        foreach(var (property,label) in columns)grid.Columns.Add(new DataGridViewTextBoxColumn{DataPropertyName=property,HeaderText=label});
        var find=new Button{Text="Tìm kiếm",AutoSize=true};bar.Controls.AddRange(new Control[]{search,find,choose});Controls.Add(grid);Controls.Add(bar);
        choose.Click+=(_,_)=>Accept();grid.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0)Accept();};
        find.Click+=async(_,_)=>await LoadRows();
        search.KeyDown+=async(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await LoadRows();}};
        Shown+=async(_,_)=>await LoadRows();
    }
    protected override void ConfigureWorkspace()
    {
        var buttons=UiTheme.Descendants(this).OfType<Button>().ToArray();var find=buttons.First(x=>x.Text=="Tìm kiếm");
        var cancel=Ui.Button("Hủy",()=>{DialogResult=DialogResult.Cancel;Close();});cancel.DialogResult=DialogResult.Cancel;
        Padding=UiTheme.Insets(20);ClientSize=UiTheme.Size(880,600);Ui.Page(this,"",Ui.Stack(new UiInputRow(Ui.Field("Tìm mã hoặc tên",search),find),Ui.Card("Danh sách",Ui.Grid(grid,300))),Ui.Footer("",cancel,choose));
        AcceptButton=choose;CancelButton=cancel;
    }
    private void Accept(){if(busy)return;if(grid.CurrentRow?.DataBoundItem is T item){Selection=item;DialogResult=DialogResult.OK;Close();}}
    private async Task LoadRows()
    {
        if(busy)return;busy=true;bar.Enabled=false;grid.Enabled=false;
        try
        {
            var all=new List<T>();int fetchOffset=0;
            while(all.Count<2000)
            {
                var chunk=await new CatalogClientController().CallAsync<T[]>(command,new CatalogQuery(search.Text,fetchOffset),session);
                all.AddRange(chunk);
                if(chunk.Length<100)break;
                fetchOffset+=100;
            }
            if(IsDisposed)return;pager.SetItems(all);choose.Enabled=all.Count>0;
        }
        catch(Exception ex) when(ex is InvalidOperationException or IOException or SocketException or JsonException or OperationCanceledException){if(!IsDisposed){pager.SetItems(Array.Empty<T>());choose.Enabled=false;UiDialog.Show(this,"Chưa tải được danh sách: "+ex.Message,"Chọn dữ liệu");}}
        finally{busy=false;if(!IsDisposed){bar.Enabled=true;grid.Enabled=true;}}
    }
}
