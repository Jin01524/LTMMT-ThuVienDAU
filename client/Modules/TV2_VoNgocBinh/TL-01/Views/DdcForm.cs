namespace ThuVienDAU.Catalog;

public sealed class DdcForm : StyledForm
{
    private readonly CatalogClientController api=new();
    private readonly string session;
    private readonly TreeView tree=new(){BorderStyle=BorderStyle.None,HideSelection=false,Font=UiTheme.Font(14),DrawMode=TreeViewDrawMode.OwnerDrawText};
    private readonly TextBox query=new(){MaxLength=100},code=new(){MaxLength=64},parentCode=new(){MaxLength=64,PlaceholderText="Nhập hoặc chọn mã cha (tùy chọn)"},name=new(){MaxLength=200},source=new(){MaxLength=600},reference=new(){MaxLength=150},composition=new(){MaxLength=600};
    private readonly CheckBox confirmed=new(){Text="Tôi đã trực tiếp đối chiếu mã và tên mục với bản in.",AutoSize=false,Height=44};
    private readonly Label status=Ui.Label("Chọn mục hoặc thêm mục mới để bắt đầu.",13,false,42);
    private DdcItem? selected;
    private int offset;
    private bool busy;
    private DdcItem[] displayedRows=[];
    public DdcForm(string session)
    {
        this.session=session;Text="Phân loại DDC23";ClientSize=new(1120,720);StartPosition=FormStartPosition.CenterParent;
        tree.AfterSelect+=(_,e)=>{if(e.Node?.Tag is DdcItem value)Display(value);};
        UiGridSelection.AttachTree(tree,()=>Display(null),IsEditorControl);
        tree.DrawNode+=(_,e)=>{var active=(e.State&TreeNodeStates.Selected)!=0;using var fill=new SolidBrush(active?UiTheme.Tint:Color.White);e.Graphics.FillRectangle(fill,e.Bounds);TextRenderer.DrawText(e.Graphics,e.Node?.Text??"",UiTheme.Font(14,active?FontStyle.Bold:FontStyle.Regular),e.Bounds,active?UiTheme.Primary:UiTheme.Text,TextFormatFlags.VerticalCenter);};
        query.KeyDown+=async(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;offset=0;await LoadRows();}};
        UiSearchDropdown.Attach(parentCode,ProvideParentOptionsAsync);
        Shown+=async(_,_)=>await LoadRows();
        ConfigureRefresh(async()=>
        {
            if(busy)return;
            var currentCode=selected?.MaDDC;var previousRows=displayedRows;
            await LoadRows();
            if(!ReferenceEquals(previousRows,displayedRows))Display(displayedRows.FirstOrDefault(r=>r.MaDDC==currentCode));
        },()=>code.Text!=(selected?.MaDDC??"")||parentCode.Text!=(selected?.MaCha??"")||name.Text!=(selected?.TenMuc??"")
            ||source.Text!=(selected?.NguonThamKhao??"")||reference.Text!=(selected?.ViTriTraBanIn??"")
            ||composition.Text!=(selected?.CachGhepSo??"")||confirmed.Checked!=(selected?.DaDoiChieu??false));
    }
    private bool IsEditorControl(Control c)
    {
        Control[] editors=[code,parentCode,name,source,reference,composition,confirmed];
        return editors.Any(ed=>ReferenceEquals(c,ed)||(c.Parent is UiField&&c.Controls.Contains(ed)));
    }
    private async Task<UiDropdownOption[]?> ProvideParentOptionsAsync(string filterText)
    {
        if(displayedRows.Length==0)await LoadRows();
        if(IsDisposed)return null;
        var current=code.Text.Trim();
        return CatalogEditor.FilterDdcOptions(
            displayedRows.Where(x=>!string.Equals(x.MaDDC,current,StringComparison.OrdinalIgnoreCase)),
            filterText,"(Không có mã cha)");
    }
    protected override void ConfigureWorkspace()
    {
        var find=Ui.AsyncButton("Tìm kiếm",async()=>{offset=0;await LoadRows();});
        var add=Ui.Button("Thêm mục mới",()=>{UiGridSelection.ResetTreeSelection(tree);Display(null);});
        var previous=Ui.AsyncButton("Trang trước",async()=>{offset=Math.Max(0,offset-100);await LoadRows();});
        var next=Ui.AsyncButton("Trang sau",async()=>{offset+=100;await LoadRows();});
        var left=Ui.Card("Danh mục phân loại",Ui.Stack(Ui.Field("Tìm mã hoặc tên mục",query),Ui.Actions(find,add),Ui.Grid(tree,300),Ui.Actions(previous,next)));
        var right=Ui.Card("Thông tin mục phân loại",Ui.Stack(new UiColumns(Ui.Field("Mã phân loại *",code),Ui.Field("Mã cha (nếu có)",parentCode)),new UiColumns(Ui.Field("Tên mục *",name),Ui.Field("Nguồn tham khảo *",source)),new UiColumns(Ui.Field("Tập / trang / mục trong bản in",reference),Ui.Field("Căn cứ ghép số (nếu dùng)",composition)),confirmed,Ui.Note("Khi xác nhận đã đối chiếu, vị trí tra bản in là bắt buộc.","warn"),status));
        Ui.Page(this,"",new UiColumns(left,right){FirstFraction=.36f,StackBelow=850},Ui.Footer("",Ui.AsyncButton("Lưu mục phân loại",Save,true)));
    }
    private void Display(DdcItem? value)
    {
        selected=value;code.Text=value?.MaDDC??"";code.ReadOnly=value is not null;parentCode.Text=value?.MaCha??"";name.Text=value?.TenMuc??"";source.Text=value?.NguonThamKhao??"";reference.Text=value?.ViTriTraBanIn??"";composition.Text=value?.CachGhepSo??"";confirmed.Checked=value?.DaDoiChieu??false;
        status.Text=value is null?"Mục mới, chưa lưu.":value.DaDoiChieu?"Đã đối chiếu bản in.":"Chưa đối chiếu bản in.";
    }
    private async Task LoadRows()
    {
        if(busy)return;busy=true;UseWaitCursor=true;
        try{await FetchRowsAsync();}
        catch(Exception ex) when(ex is InvalidOperationException or IOException or System.Net.Sockets.SocketException or OperationCanceledException or System.Text.Json.JsonException){if(!IsDisposed){status.Text="Chưa tải được danh mục.";UiDialog.Show(this,ex.Message,"DDC23",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
        finally{busy=false;if(!IsDisposed)UseWaitCursor=false;}
    }
    private async Task FetchRowsAsync()
    {
        var rows=await api.CallAsync<DdcItem[]>("TV2_DDC_LIST",new CatalogQuery(query.Text,offset),session);
        displayedRows=rows;
        if(IsDisposed)return;tree.BeginUpdate();tree.Nodes.Clear();var nodes=rows.ToDictionary(x=>x.MaDDC,x=>new TreeNode(x.MaDDC+" · "+x.TenMuc){Tag=x});
        foreach(var row in rows){if(row.MaCha is not null&&nodes.TryGetValue(row.MaCha,out var parent)&&row.MaCha!=row.MaDDC)parent.Nodes.Add(nodes[row.MaDDC]);else tree.Nodes.Add(nodes[row.MaDDC]);}
        tree.ExpandAll();UiGridSelection.ResetTreeSelection(tree);tree.EndUpdate();status.Text=$"{rows.Length} mục · từ dòng {offset+1}";
    }
    private async Task Save()
    {
        if(busy)return;
        if(string.IsNullOrWhiteSpace(code.Text)||string.IsNullOrWhiteSpace(name.Text)||string.IsNullOrWhiteSpace(source.Text)){status.Text="Nhập mã DDC, tên mục và nguồn tham khảo.";return;}
        if(confirmed.Checked&&string.IsNullOrWhiteSpace(reference.Text)){status.Text="Nhập vị trí tra bản in khi xác nhận đã đối chiếu.";reference.Focus();return;}
        busy=true;UseWaitCursor=true;
        DdcItem? saved=null;
        try
        {
            var result=await api.CallAsync<DdcItem>("TV2_DDC_SAVE",new DdcItem(code.Text,parentCode.Text,name.Text,source.Text,confirmed.Checked,reference.Text,composition.Text,Revision:selected?.Revision??""),session);
            if(IsDisposed)return;
            await FetchRowsAsync();
            UiGridSelection.ResetTreeSelection(tree);
            Display(null);
            status.Text=$"Đã lưu mục {result.MaDDC} và sẵn sàng nhập mục mới.";
            saved=result;
        }
        catch(Exception ex) when(ex is InvalidOperationException or IOException or System.Net.Sockets.SocketException or OperationCanceledException or System.Text.Json.JsonException){if(!IsDisposed)UiDialog.Show(this,ex.Message,"Lưu DDC23",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        finally{busy=false;if(!IsDisposed)UseWaitCursor=false;}
        if(saved is not null&&!IsDisposed)
            UiDialog.Show(this,$"Đã lưu mục phân loại DDC {saved.MaDDC} · {saved.TenMuc} thành công.","Thành công",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
}
