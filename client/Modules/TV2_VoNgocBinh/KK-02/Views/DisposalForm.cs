namespace ThuVienDAU.Catalog;
public sealed partial class DisposalForm : WorkForm
{
    private readonly DataGridView grid=Grid();private readonly TextBox search=new(){Width=190,PlaceholderText="Mã ĐKCB / lý do",MaxLength=100};private readonly UiGridPager pager;
    public DisposalForm(string session):base(session,"KK-02 · Đề nghị và quyết định thanh lý")
    {
        pager=UiGridPager.Attach(grid,350);
        Content.Controls.Add(grid);Bar.Controls.Add(search);Button("Tải danh sách",()=>LoadRows());
        search.KeyDown+=async(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await Run(()=>LoadRows());}};
        Button("Biên mục · Đề nghị",async()=>
        {
            var copy=ChooseCopy();if(copy is null)return;
            var roundOptions=new List<CatalogChoice>{new("","(Không gắn đợt kiểm kê)")};
            try
            {
                var stockTable=await Api.CallAsync<TableResult>("TV2_STOCK_LIST",new CatalogQuery(),Session);
                var idCol=Array.IndexOf(stockTable.Cot,"IdKiemKe");
                var nameCol=Array.IndexOf(stockTable.Cot,"TenKiemKe");
                var statusCol=Array.IndexOf(stockTable.Cot,"TrangThai");
                if(idCol>=0)
                {
                    foreach(var row in stockTable.Dong)
                    {
                        var st=statusCol>=0&&statusCol<row.Length?row[statusCol]:"";
                        if(string.Equals(st,"HOAN_TAT",StringComparison.OrdinalIgnoreCase))
                        {
                            var rid=row[idCol]??"";
                            var rname=nameCol>=0&&nameCol<row.Length?row[nameCol]??"":"";
                            if(rid.Length>0)roundOptions.Add(new(rid,$"Đợt #{rid} · {rname}"));
                        }
                    }
                }
            }
            catch { }
            using var f=new CatalogEditor("Đề nghị thanh lý · "+copy.SoDangKyCaBiet);
            var reason=f.TextField("Lý do đề nghị",null,500);
            var stock=f.OptionChoice("Đợt kiểm kê đã hoàn tất (tùy chọn)",roundOptions.Cast<object>().ToArray(),roundOptions[0]);
            if(f.ShowDialog(this)!=DialogResult.OK)return;
            var chosenCode=(stock.SelectedItem as CatalogChoice)?.Code??"";
            int? id=int.TryParse(chosenCode,out var n)&&n>0?n:null;
            await Api.CallAsync<object>("TV2_DISPOSAL_CREATE",new DisposalCreate(copy.IdBanTaiLieu,reason.Text,id),Session);await LoadRows(keepPage:true);
            if(!IsDisposed)UiDialog.Show(this,$"Đã lập đề nghị thanh lý cho bản sách {copy.SoDangKyCaBiet} thành công.\nĐề nghị đang chờ Quản lý thư viện xét duyệt.","Thành công",MessageBoxButtons.OK,MessageBoxIcon.Information);
        });
        Button("Quản lý · Duyệt/chốt",()=>Decide(true));Button("Quản lý · Từ chối",()=>Decide(false));
        ConfigureRefresh(()=>Run(()=>LoadRows(keepPage:true)));
        Content.Controls.Add(new Label{Dock=DockStyle.Bottom,Height=46,Text="Biên mục lập đề nghị; Quản lý thư viện duyệt/chốt. Căn cứ quyết định lưu trong nhật ký.\nSách đang mượn không được thanh lý. Không xóa sách hoặc chứng từ; kiểm kê thiếu không tự thanh lý."});Shown+=async(_,_)=>await Run(()=>LoadRows());
    }
    private async Task LoadRows(bool keepPage=false)
    {
        string[] cols=Array.Empty<string>();var rows=new List<string?[]>();int off=0;
        while(rows.Count<2000){var page=await Api.CallAsync<TableResult>("TV2_DISPOSAL_LIST",new CatalogQuery(search.Text,off),Session);cols=page.Cot;rows.AddRange(page.Dong);if(page.Dong.Length<100)break;off+=100;}
        pager.SetTable(new(cols,rows.ToArray()),resetPage:!keepPage);
        Status.Text=$"{rows.Count} đề nghị · tối đa 5 dòng/trang";
    }
    private async Task Decide(bool accept)
    {
        var id=SelectedId(grid,"IdThanhLy");using var f=new CatalogEditor((accept?"Duyệt/chốt":"Từ chối")+" đề nghị #"+id);var basis=f.TextField("Căn cứ quyết định",null,500);if(f.ShowDialog(this)!=DialogResult.OK)return;
        await Api.CallAsync<object>("TV2_DISPOSAL_DECIDE",new DisposalDecision(id,accept,basis.Text),Session);await LoadRows(keepPage:true);
        if(!IsDisposed)UiDialog.Show(this,accept?$"Đã duyệt và chốt thanh lý đề nghị #{id} thành công.":$"Đã từ chối đề nghị thanh lý #{id}.","Thành công",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
}
