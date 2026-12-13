namespace ThuVienDAU.Catalog;
public sealed partial class StockReportForm : WorkForm
{
    private readonly DataGridView grid=Grid();private readonly UiGridPager pager;private TableResult? loaded;private string context="";
    private readonly DateTimePicker from=new(){ShowCheckBox=true,Checked=false,Format=DateTimePickerFormat.Short,Width=130},to=new(){ShowCheckBox=true,Checked=false,Format=DateTimePickerFormat.Short,Width=130};
    private readonly TextBox ddc=new(){Width=160,MaxLength=64,PlaceholderText="Tất cả mã DDC"};private readonly ComboBox type=new(){Width=170,DropDownStyle=ComboBoxStyle.DropDownList};
    private DdcItem[]? cachedDdc;
    public StockReportForm(string session):base(session,"BC-02 · Thống kê tài liệu và kho")
    {
        pager=UiGridPager.Attach(grid,350);
        type.Items.AddRange(new CatalogChoice[]{new("","Tất cả loại tài liệu"),new("SACH","Sách"),new("DO_AN","Đồ án"),new("LUAN_VAN","Luận văn"),new("KHAC","Khác")});
        type.SelectedIndex=0;
        UiSearchDropdown.Attach(ddc,ProvideDdcFilterOptionsAsync,barToExclude:Bar);
        Bar.Controls.Add(new Label{Text="Ngày nhập từ / đến",AutoSize=true,Padding=new Padding(0,8,0,0)});Bar.Controls.AddRange(new Control[]{from,to,ddc,type});Content.Controls.Add(grid);
        Button("Lập báo cáo",LoadReport);Button("Xuất CSV",()=>{if(loaded is null)throw new InvalidOperationException("Lập báo cáo trước.");Export(loaded,"Thong_ke_kho",context);return Task.CompletedTask;});
        Button("Báo cáo kiểm kê",()=>{using var f=new StocktakeForm(Session);f.ShowDialog(this);return Task.CompletedTask;});
        ConfigureRefresh(()=>Run(LoadReport));
        Content.Controls.Add(new Label{Dock=DockStyle.Bottom,Height=55,Text="Không chọn ngày: tồn kho hiện tại, kể cả đầu tài liệu chưa có bản. Chọn ngày: lọc theo ngày nhập bản sách.\nSố đầu đếm DISTINCT, không cộng thêm do nhiều bản/MARC. MARC đã kiểm chỉ tính khi còn khớp phiên đầu tài liệu.\nCác bản sách chưa biết ngày nhập không được tính khi lọc khoảng ngày."});Shown+=async(_,_)=>await Run(LoadReport);
    }
    private async Task<UiDropdownOption[]?> ProvideDdcFilterOptionsAsync(string filterText)
    {
        if(cachedDdc is null)await Run(async()=>cachedDdc=await Api.CallAsync<DdcItem[]>("TV2_DDC_LIST",new CatalogQuery(),Session));
        if(cachedDdc is null||IsDisposed)return null;
        return CatalogEditor.FilterDdcOptions(cachedDdc,filterText,"(Tất cả mã DDC)");
    }
    private async Task LoadReport()
    {
        var selectedType=(type.SelectedItem as CatalogChoice)?.Code??"";
        var q=new ReportFilter(from.Checked?DateOnly.FromDateTime(from.Value):null,to.Checked?DateOnly.FromDateTime(to.Value):null,string.IsNullOrWhiteSpace(ddc.Text)?null:ddc.Text,selectedType);
        loaded=await Api.CallAsync<TableResult>("TV2_REPORT",q,Session);context=$"Ngày nhập {q.TuNgay?.ToString()??"không giới hạn"} → {q.DenNgay?.ToString()??"không giới hạn"}; DDC={q.MaDDC??"tất cả"}; loại={q.LoaiTaiLieu}; thời điểm {DateTime.Now:dd/MM/yyyy HH:mm}";pager.SetTable(loaded,resetPage:false);Status.Text=context;
    }
}
