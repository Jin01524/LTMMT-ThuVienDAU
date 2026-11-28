namespace ThuVienDAU.Catalog;

public sealed class DdcForm : StyledForm
{
    private readonly CatalogClientController api=new();
    private readonly string session;
    private readonly TreeView tree=new(){BorderStyle=BorderStyle.None,HideSelection=false,Font=UiTheme.Font(14),DrawMode=TreeViewDrawMode.OwnerDrawText};
    private readonly TextBox query=new(){MaxLength=100},code=new(){MaxLength=64},parentCode=new(){MaxLength=64},name=new(){MaxLength=200},source=new(){MaxLength=600,Text="DDC23 · tiếng Việt · rút gọn"},reference=new(){MaxLength=150},composition=new(){MaxLength=600};
    private readonly CheckBox confirmed=new(){Text="Tôi đã trực tiếp đối chiếu mã và tên mục với bản in.",AutoSize=false,Height=44};
    private readonly Label status=Ui.Label("Chọn mục hoặc thêm mục mới để bắt đầu.",13,false,42);
    private DdcItem? selected;
    private int offset;
    private bool busy;
    public DdcForm(string session)
    {
        this.session=session;Text="Phân loại DDC23";ClientSize=new(1120,720);StartPosition=FormStartPosition.CenterParent;
        tree.AfterSelect+=(_,e)=>{if(e.Node?.Tag is DdcItem value)Display(value);};
        tree.DrawNode+=(_,e)=>{var active=(e.State&TreeNodeStates.Selected)!=0;using var fill=new SolidBrush(active?UiTheme.Tint:Color.White);e.Graphics.FillRectangle(fill,e.Bounds);TextRenderer.DrawText(e.Graphics,e.Node?.Text??"",UiTheme.Font(14,active?FontStyle.Bold:FontStyle.Regular),e.Bounds,active?UiTheme.Primary:UiTheme.Text,TextFormatFlags.VerticalCenter);};
        query.KeyDown+=async(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;offset=0;await LoadRows();}};
        Shown+=async(_,_)=>await LoadRows();
    }
    protected override void ConfigureWorkspace()
    {
        var find=Ui.AsyncButton("Tìm mục",async()=>{offset=0;await LoadRows();});
        var add=Ui.Button("Thêm mục mới",()=>Display(null));
        var previous=Ui.AsyncButton("Trang trước",async()=>{offset=Math.Max(0,offset-100);await LoadRows();});
        var next=Ui.AsyncButton("Trang sau",async()=>{offset+=100;await LoadRows();});
        var left=Ui.Card("Danh mục phân loại",Ui.Stack(Ui.Field("Tìm mã hoặc tên mục",query),Ui.Actions(find,add),Ui.Grid(tree,300),Ui.Actions(previous,next),Ui.Note("Cây thể hiện các mục trong trang kết quả hiện tại; không gán mã tự động theo ngành.")));
        var right=Ui.Card("Thông tin mục phân loại",Ui.Stack(new UiColumns(Ui.Field("Mã phân loại *",code),Ui.Field("Mã cha (nếu có)",parentCode)),new UiColumns(Ui.Field("Tên mục *",name),Ui.Field("Nguồn tham khảo *",source)),new UiColumns(Ui.Field("Tập / trang / mục trong bản in",reference),Ui.Field("Căn cứ ghép số (nếu dùng)",composition)),confirmed,Ui.Note("Khi xác nhận đã đối chiếu, vị trí tra bản in là bắt buộc. Mã DDC mô tả chủ đề; vị trí dãy kệ/ngăn được lưu riêng.","warn"),status));
        Ui.Page(this,"Thêm hoặc sửa mục phân loại, ghi nguồn và đối chiếu trực tiếp bằng DDC23 bản in tiếng Việt rút gọn.",new UiColumns(left,right){FirstFraction=.36f,StackBelow=850},Ui.Footer("Có thể lưu mục chưa đối chiếu. Chỉ xác nhận sau khi cán bộ tra bản in.",Ui.AsyncButton("Lưu mục phân loại",Save,true)));
    }
    private void Display(DdcItem? value)
    {
        selected=value;code.Text=value?.MaDDC??"";code.ReadOnly=value is not null;parentCode.Text=value?.MaCha??"";name.Text=value?.TenMuc??"";source.Text=value?.NguonThamKhao??"DDC23 · tiếng Việt · rút gọn";reference.Text=value?.ViTriTraBanIn??"";composition.Text=value?.CachGhepSo??"";confirmed.Checked=value?.DaDoiChieu??false;
        status.Text=value is null?"Mục mới, chưa lưu.":value.DaDoiChieu?"Đã đối chiếu bản in.":"Chưa đối chiếu bản in.";
    }
    private async Task LoadRows()
    {
        if(busy)return;busy=true;
        try
        {
            var rows=await api.CallAsync<DdcItem[]>("TV2_DDC_LIST",new CatalogQuery(query.Text,offset),session);
            if(IsDisposed)return;tree.BeginUpdate();tree.Nodes.Clear();var nodes=rows.ToDictionary(x=>x.MaDDC,x=>new TreeNode(x.MaDDC+" · "+x.TenMuc){Tag=x});
            foreach(var row in rows){if(row.MaCha is not null&&nodes.TryGetValue(row.MaCha,out var parent)&&row.MaCha!=row.MaDDC)parent.Nodes.Add(nodes[row.MaDDC]);else tree.Nodes.Add(nodes[row.MaDDC]);}
            tree.ExpandAll();tree.EndUpdate();status.Text=$"{rows.Length} mục · từ dòng {offset+1}";
        }
        catch(Exception ex) when(ex is InvalidOperationException or IOException or System.Net.Sockets.SocketException or OperationCanceledException or System.Text.Json.JsonException){if(!IsDisposed){status.Text="Chưa tải được danh mục.";UiDialog.Show(this,ex.Message,"DDC23",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
        finally{busy=false;}
    }
    private async Task Save()
    {
        if(busy)return;
        if(string.IsNullOrWhiteSpace(code.Text)||string.IsNullOrWhiteSpace(name.Text)||string.IsNullOrWhiteSpace(source.Text)){status.Text="Nhập mã DDC, tên mục và nguồn tham khảo.";return;}
        if(confirmed.Checked&&string.IsNullOrWhiteSpace(reference.Text)){status.Text="Nhập vị trí tra bản in khi xác nhận đã đối chiếu.";reference.Focus();return;}
        busy=true;
        try
        {
            var result=await api.CallAsync<DdcItem>("TV2_DDC_SAVE",new DdcItem(code.Text,parentCode.Text,name.Text,source.Text,confirmed.Checked,reference.Text,composition.Text,Revision:selected?.Revision??""),session);
            if(IsDisposed)return;Display(result);status.Text="Đã lưu mục phân loại và ghi nhật ký.";
        }
        catch(Exception ex) when(ex is InvalidOperationException or IOException or System.Net.Sockets.SocketException or OperationCanceledException or System.Text.Json.JsonException){if(!IsDisposed)UiDialog.Show(this,ex.Message,"Lưu DDC23",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        finally{busy=false;}
    }
}
