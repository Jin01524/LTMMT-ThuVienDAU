using System.Net.Sockets;
using System.Text.Json;
namespace ThuVienDAU.Catalog;
public sealed partial class CatalogWorkspaceForm : StyledForm
{
    public CatalogWorkspaceForm(ThuVienDAU.Models.SessionInfo? session=null)
    {
        Text="TV2 · Biên mục thư viện"; Size=new Size(740,780); StartPosition=FormStartPosition.CenterParent;
        var layout=new FlowLayoutPanel { Dock=DockStyle.Fill,Padding=new Padding(24),FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true };
        var token=new TextBox { Width=620,UseSystemPasswordChar=true,PlaceholderText="Phiên Biên mục do server cấp (token demo chỉ dùng trên loopback)" };
        layout.Controls.Add(new Label { Text="Tài liệu · DDC23 tiếng Việt rút gọn",AutoSize=true,Font=new Font("Segoe UI",16,FontStyle.Bold) });
        layout.Controls.Add(new Label { Text="Chế độ thử loopback: nhập token do server cấp; chạy thông thường dùng phiên đăng nhập.",AutoSize=true });
        layout.Controls.Add(token);
        if(session is not null){token.Text=session.SessionId;token.Visible=false;}
        var sessionLabel=layout.Controls.OfType<Label>().Last();
        if(session is not null)sessionLabel.Text=$"Đã đăng nhập: {session.DisplayName} ({session.Role})";
        var modules=new (string Name,Func<string,Form> Create)[]{("TL-01 · Danh mục DDC23",s=>new DdcForm(s)),("TL-02 · Hồ sơ đầu tài liệu",s=>new TitleForm(s)),("TL-03 · Biên mục MARC21",s=>new MarcForm(s)),("TL-04 · Bản sách",s=>new CopyForm(s)),("TL-04 · Dãy kệ/ngăn",s=>new LocationForm(s)),("TL-05 · Đồ án, luận văn và PDF",s=>new ProjectForm(s)),("TL-07 · In nhãn ĐKCB và nhãn gáy",s=>new LabelForm(s)),("KK-01 · Kiểm kê kho",s=>new StocktakeForm(s)),("KK-02 · Thanh lý",s=>new DisposalForm(s)),("BC-02 · Thống kê tài liệu và kho",s=>new StockReportForm(s))};
        foreach(var (name,create) in modules)
        {
            var button=new Button { Text=name,Width=620,Height=44 };
            button.Click+=(_,_)=> { if(string.IsNullOrWhiteSpace(token.Text)) { UiDialog.Show(this,"Nhập phiên Biên mục trước.");return; } using var form=create(token.Text.Trim()); form.ShowDialog(this); };
            layout.Controls.Add(button);
        }
        Controls.Add(layout);
    }
}
public abstract class CatalogListForm<T> : StyledForm where T : class
{
    protected readonly CatalogClientController Controller=new();
    protected readonly string Session;
    protected readonly Panel Body=new() { Dock=DockStyle.Fill };
    private readonly string listCommand,saveCommand;
    private readonly bool isReadOnly;
    protected readonly DataGridView Grid=new() { Dock=DockStyle.Fill,ReadOnly=true,AutoGenerateColumns=true,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false };
    private readonly TextBox query=new() { Width=260,PlaceholderText="Tìm mã hoặc tên (nội bộ Biên mục)",MaxLength=100 };
    private readonly Label status=new() { AutoSize=true,Padding=new Padding(8) };
    private readonly FlowLayoutPanel toolbar=new() { Dock=DockStyle.Top,Height=52,Padding=new Padding(8) };
    private readonly UiGridPager pager;
    private bool busy;
    protected CatalogListForm(string session,string title,string list,string save,bool readOnly=false)
    {
        Session=session;listCommand=list;saveCommand=save;isReadOnly=readOnly;Text=title;Size=new Size(1180,700);MinimumSize=new Size(900,540);StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10);
        pager=UiGridPager.Attach(Grid,350);
        var search=new Button { Text="Tìm kiếm",AutoSize=true };var add=new Button { Text="Thêm mới",AutoSize=true };var edit=new Button { Text="Xem / sửa",AutoSize=true };
        if(readOnly)
        {
            add.Visible=add.Enabled=false;
            edit.Visible=edit.Enabled=false;
            query.PlaceholderText="Tìm mã, số ĐKCB hoặc nhan đề (chỉ xem)";
        }
        toolbar.Controls.AddRange(new Control[]{query,search,add,edit});
        search.Click+=async(_,_)=>await LoadRows();
        add.Click+=async(_,_)=>await EditAndSave(null); edit.Click+=async(_,_)=>{if(Grid.CurrentRow?.DataBoundItem is T row) await EditAndSave(row);else UiDialog.Show(this,"Chọn một dòng để xem/sửa.");};
        Grid.CellDoubleClick+=async(_,e)=>{ if(!isReadOnly && e.RowIndex>=0) await EditAndSave(Grid.Rows[e.RowIndex].DataBoundItem as T); };
        query.KeyDown+=async(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await LoadRows();}};
        Body.Controls.Add(Grid);Controls.Add(Body);Controls.Add(toolbar);Controls.Add(new Panel { Dock=DockStyle.Bottom,Height=36,Controls={status} });
        Grid.DataBindingComplete+=(_,_)=>
        {
            var labels=new Dictionary<string,string> { ["MaDDC"]="Mã DDC",["MaCha"]="Mã cha",["TenMuc"]="Tên mục",["NguonThamKhao"]="Nguồn tham khảo",["DaDoiChieu"]="Đã đối chiếu",["ViTriTraBanIn"]="Tập/trang bản in",["CachGhepSo"]="Căn cứ ghép số",["IdNguoiDoiChieu"]="Mã người đối chiếu",["ThoiDiemDoiChieu"]="Thời điểm đối chiếu",["IdDauTaiLieu"]="Mã đầu tài liệu",["NhanDe"]="Nhan đề",["LoaiTaiLieu"]="Loại tài liệu",["TrangThaiPhanLoai"]="Phân loại",["ViTriTraDDC"]="Vị trí tra DDC",["DangHienThi"]="Hiển thị nội bộ",["IdBanTaiLieu"]="Mã bản sách",["SoDangKyCaBiet"]="Số ĐKCB",["MaVach"]="Số ĐKCB",["IdViTri"]="Mã vị trí",["DayKe"]="Dãy kệ",["Ngan"]="Ngăn",["KyHieuXepGia"]="Ký hiệu xếp giá",["TrangThai"]="Trạng thái",["TinhTrang"]="Tình trạng",["GiaBia"]="Giá bìa (đồng)",["NgayNhap"]="Ngày nhập" };
            foreach(DataGridViewColumn col in Grid.Columns) { if(labels.TryGetValue(col.DataPropertyName,out var label))col.HeaderText=label;if(col.DataPropertyName is "Revision" or "PhienBan")col.Visible=false; }
        };
        Shown+=async(_,_)=>await LoadRows();
        ConfigureRefresh(()=>LoadRows(keepPage:true));
    }
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this, "catalog-list", new Dictionary<string,Control>{{"Grid",Grid},{"query",query},{"toolbar",toolbar},{"status",status}});
    protected abstract T? EditItem(T? item);
    protected virtual void Loaded(T[] rows) { }
    protected virtual Task<bool> OnSavedAsync(T saved, bool isNew) => Task.FromResult(false);
    protected virtual Task<bool> HandleSaveErrorAsync(T attempted, Exception ex) => Task.FromResult(false);
    private async Task LoadRows(bool keepPage=false)
    {
        if(busy)return; SetBusy(true);
        try
        {
            var all=new List<T>();int fetchOffset=0;
            while(all.Count<2000)
            {
                var chunk=await Controller.CallAsync<T[]>(listCommand,new CatalogQuery(query.Text,fetchOffset),Session);
                all.AddRange(chunk);
                if(chunk.Length<100)break;
                fetchOffset+=100;
            }
            if(IsDisposed)return;
            var rows=all.ToArray();
            pager.SetItems(rows,resetPage:!keepPage);
            Loaded(rows);
            status.Text=$"{rows.Length} dòng · tối đa 5 dòng/trang";
        }
        catch(Exception ex) when(ex is InvalidOperationException or IOException or SocketException or JsonException or OperationCanceledException) { ShowError(ex); }
        finally { SetBusy(false); }
    }
    private async Task EditAndSave(T? selected)
    {
        if(isReadOnly||busy)return;
        var item=EditItem(selected);if(item is null)return;SetBusy(true);
        T? saved=null;
        try { saved=await Controller.CallAsync<T>(saveCommand,item,Session); if(!IsDisposed) status.Text="Đã lưu và ghi nhật ký."; }
        catch(Exception ex) when(ex is InvalidOperationException or IOException or SocketException or JsonException or OperationCanceledException)
        {
            SetBusy(false);
            if(!await HandleSaveErrorAsync(item, ex)) ShowError(ex);
            return;
        }
        finally { SetBusy(false); }
        if(!IsDisposed&&saved is not null)
        {
            await LoadRows(keepPage:true);
            if(!IsDisposed)
            {
                if(await OnSavedAsync(saved, selected is null)) return;
                var actionText=selected is null?"Đã thêm mới":"Đã cập nhật";
                var msg=saved switch
                {
                    TitleItem t=>$"{actionText} đầu tài liệu #{t.IdDauTaiLieu}: \"{t.NhanDe}\" thành công.",
                    CopyItem c=>$"{actionText} bản sách thành công.\nMã ĐKCB: {c.SoDangKyCaBiet}",
                    StorageLocationItem l=>$"{actionText} vị trí lưu trữ: Dãy {l.DayKe} · Ngăn {l.Ngan} thành công.",
                    _=>$"{actionText} dữ liệu thành công."
                };
                UiDialog.Show(this,msg,"Thành công",MessageBoxButtons.OK,MessageBoxIcon.Information);
            }
        }
    }
    private void ShowError(Exception ex) { if(!IsDisposed) UiDialog.Show(this,ex is OperationCanceledException ? "Hết thời gian chờ server. Tải lại để kiểm tra trước khi lưu lại." : ex is SocketException ? "Không kết nối được server TCP. Kiểm tra địa chỉ/cổng." : ex.Message,"Biên mục",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
    private void SetBusy(bool value) { busy=value;if(IsDisposed)return;toolbar.Enabled=!value;Grid.Enabled=!value;Enabled=!value;UseWaitCursor=value; }
}
public sealed partial class CatalogEditor : StyledForm
{
    private readonly UiStack fields=new(){Gap=16};
    private readonly List<Control> inputs=[];
    public CatalogEditor(string title)
    {
        Text=title;ClientSize=UiTheme.Size(840,650);MinimumSize=UiTheme.Size(700,520);StartPosition=FormStartPosition.CenterParent;
        var save=Ui.Button("Lưu",()=>DialogResult=DialogResult.OK,true);save.DialogResult=DialogResult.OK;
        var cancel=Ui.Button("Hủy",()=>DialogResult=DialogResult.Cancel);cancel.DialogResult=DialogResult.Cancel;
        var content=Ui.Card(title,fields);Padding=UiTheme.Insets(22);
        Ui.Page(this,"",content,Ui.Footer("",cancel,save));
        AcceptButton=save;CancelButton=cancel;
    }
    public void ValidateOnSave(Func<string?> validate)
    {
        FormClosing+=(_,e)=>{if(DialogResult!=DialogResult.OK)return;var error=validate();if(error is null)return;e.Cancel=true;DialogResult=DialogResult.None;UiDialog.Show(this,error,"Kiểm tra dữ liệu",MessageBoxButtons.OK,MessageBoxIcon.Warning);};
    }
    public TextBox Picker(string label,string text,Action<TextBox> choose,Action<TextBox>? clear=null)
    {
        var box=new TextBox{Text=text,ReadOnly=true};var pick=Ui.Button("Chọn",()=>choose(box));
        var buttons=new List<Button>{pick};if(clear is not null)buttons.Add(Ui.Button("Bỏ",()=>clear(box)));
        AddView(new UiInputRow(Ui.Field(label,box),buttons.ToArray()));return box;
    }
    public ComboBox LabeledChoice(string label,string value,Dictionary<string,string> values)
    {
        var choices=values.Select(x=>new CatalogChoice(x.Key,x.Value)).ToArray();var input=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};input.Items.AddRange(choices);input.SelectedItem=choices.First(x=>x.Code==value);AddView(Ui.Field(label,input));return input;
    }
    public DateTimePicker DateField(string label,DateOnly? value)
    {
        var input=new DateTimePicker{Format=DateTimePickerFormat.Custom,CustomFormat="dd/MM/yyyy",ShowCheckBox=true,Value=value?.ToDateTime(TimeOnly.MinValue)??DateTime.Today,Checked=value.HasValue};AddView(Ui.Field(label,input));return input;
    }
    public TextBox TextField(string label,string? value,int max,bool readOnly=false)
    {var input=new TextBox{Text=value??"",MaxLength=max,ReadOnly=readOnly};AddView(Ui.Field(label,input));return input;}
    public TextBox DropdownField(string label,string? value,int max,string placeholder,Func<Task> open)
    {
        var input=new TextBox{Text=value??"",MaxLength=max,PlaceholderText=placeholder};
        Ui.MakeDropdown(input,open);
        AddView(Ui.Field(label,input));
        return input;
    }
    public (TextBox Input,UiSearchDropdown Dropdown) SearchDropdownField(string label,string? value,int max,string placeholder,Func<string,Task<UiDropdownOption[]?>> provideOptions,Action<UiDropdownOption>? onPicked=null,Action<string>? onTyped=null,bool editable=true)
    {
        var input=new TextBox{Text=value??"",MaxLength=max,PlaceholderText=placeholder};
        var dropdown=UiSearchDropdown.Attach(input,provideOptions,onPicked,onTyped,editable:editable);
        AddView(Ui.Field(label,input));
        return (input,dropdown);
    }
    public static UiDropdownOption[] FilterDdcOptions(IEnumerable<DdcItem> source,string query,string? emptyLabel=null,Func<DdcItem,string>? formatLabel=null,bool attachTag=false)
    {
        var q=query.Trim();
        var filtered=q.Length==0
            ? source.OrderBy(d=>d.MaDDC,StringComparer.Ordinal).ToArray()
            : source.Where(d=>d.MaDDC.Contains(q,StringComparison.OrdinalIgnoreCase)||d.TenMuc.Contains(q,StringComparison.OrdinalIgnoreCase))
                .OrderBy(d=>d.MaDDC.StartsWith(q,StringComparison.OrdinalIgnoreCase)?0:d.MaDDC.Contains(q,StringComparison.OrdinalIgnoreCase)?1:2)
                .ThenBy(d=>d.MaDDC,StringComparer.Ordinal)
                .ToArray();
        var items=new List<UiDropdownOption>();
        if(q.Length==0&&!string.IsNullOrEmpty(emptyLabel))items.Add(new("",emptyLabel));
        foreach(var d in filtered)
            items.Add(new(d.MaDDC,formatLabel is not null?formatLabel(d):$"{d.MaDDC} · {d.TenMuc}",attachTag?d:null));
        return [..items];
    }
    public ComboBox Choice(string label,string value,params string[] values)
    {var input=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};input.Items.AddRange(values);input.SelectedItem=value;AddView(Ui.Field(label,input));return input;}
    public ComboBox OptionChoice(string label,object[] options,object? selected=null)
    {
        var input=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
        input.Items.AddRange(options);
        if(selected is not null)input.SelectedItem=selected;
        else if(input.Items.Count>0)input.SelectedIndex=0;
        AddView(Ui.Field(label,input));
        return input;
    }
    public CheckBox Check(string label,bool value){var input=new CheckBox{Text=label,Checked=value,AutoSize=false,Height=UiTheme.Px(44)};AddView(input);return input;}
    public void Hint(string text)=>AddView(Ui.Note(text,"warn"));
    private void AddView(Control input)
    {
        inputs.Add(input);foreach(var field in inputs)field.Parent=null;
        var old=fields.Controls.Cast<Control>().ToArray();fields.Controls.Clear();foreach(var row in old)row.Dispose();
        for(int i=0;i<inputs.Count;)
        {
            if(i+1<inputs.Count && inputs[i] is (UiField or UiInputRow) && inputs[i+1] is (UiField or UiInputRow))
            { fields.Controls.Add(new UiColumns(inputs[i],inputs[i+1])); i+=2; }
            else { fields.Controls.Add(inputs[i]); i++; }
        }
        fields.PerformLayout();
    }
}

public sealed record CatalogChoice(string Code,string Label) { public override string ToString()=>Label; }
