using System.Net.Sockets;
using System.Text.Json;
namespace ThuVienDAU.Catalog;
public sealed partial class StocktakeForm : WorkForm
{
    private sealed record StocktakeCreateOutcome(int IdKiemKe,int SoBanDuKien);
    private readonly DataGridView rounds=Grid(),details=Grid();
    private readonly UiGridPager roundsPager,detailsPager;
    private readonly TextBox name=new(){Width=210,MaxLength=200,PlaceholderText="Tên đợt kiểm kê"};
    private readonly TextBox barcode=new(){Width=180,MaxLength=100,PlaceholderText="Quét/nhập mã ĐKCB"};
    private readonly TextBox actualLocationBox=new(){MaxLength=120,PlaceholderText="Chưa chọn vị trí thực tế"};
    private readonly CheckBox damaged=new(){Text="Hư hỏng",AutoSize=true};
    private readonly UiSearchDropdown actualLocationDropdown;
    private StorageLocationItem? location,actualLocation;private StorageLocationItem[]? cachedLocations;
    private int? currentId;
    private string currentRoundName="",currentRoundState="";
    private int totalDetailRows,checkedDetailRows,missingDetailRows;
    public int UiStep { get; private set; } = 1;
    public string UiRoundState => currentRoundState;
    internal event Action? LocationStateChanged;
    internal event Action<int>? StepChangeRequested;
    public StocktakeForm(string session):base(session,"KK-01 · Kiểm kê kho")
    {
        roundsPager=UiGridPager.Attach(rounds,155);detailsPager=UiGridPager.Attach(details,280);
        var split=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1};split.RowStyles.Add(new RowStyle(SizeType.Percent,40));split.RowStyles.Add(new RowStyle(SizeType.Percent,60));rounds.Dock=DockStyle.Fill;details.Dock=DockStyle.Fill;split.Controls.Add(rounds,0,0);split.Controls.Add(details,0,1);Content.Controls.Add(split);
        actualLocationDropdown=UiSearchDropdown.Attach(
            actualLocationBox,
            ProvideActualLocationOptionsAsync,
            picked=>{if(picked.Tag is StorageLocationItem loc)SetActualLocation(loc,syncText:false);},
            _=>{actualLocation=null;LocationStateChanged?.Invoke();},
            Bar,
            editable:true);
        Bar.Controls.Add(name);
        PickerButton("Chọn vị trí",()=>
        {
            var picked=ChooseLocation();
            if(picked is null)return;
            location=picked;
            if(actualLocation is null)SetActualLocation(picked);
            Status.Text=$"Vị trí {picked.DayKe}/{picked.Ngan}";
            LocationStateChanged?.Invoke();
        });
        Button("Toàn kho",()=>{location=null;Status.Text="Phạm vi toàn kho";LocationStateChanged?.Invoke();return Task.CompletedTask;});
        PickerButton("Đổi vị trí thực tế",()=>
        {
            var picked=ChooseLocation();
            if(picked is null)return;
            SetActualLocation(picked);
            Status.Text=$"Vị trí thực tế: {FormatLocation(picked)}";
        });
        Button("Lập danh sách",async()=>
        {
            var roundName=name.Text.Trim();
            var created=await Api.CallAsync<StocktakeCreateOutcome>("TV2_STOCK_CREATE",new StocktakeCreate(name.Text,location?.IdViTri),Session);
            var createdId=created.IdKiemKe;
            var expectedCount=created.SoBanDuKien;
            name.Clear();location=null;
            await LoadRounds();
            if(createdId>0)
            {
                currentId=createdId;
                currentRoundName=roundName;
                currentRoundState="DU_KIEN";
                SelectRoundRow(createdId);
                await LoadDetail();
            }
            LocationStateChanged?.Invoke();
            if(!IsDisposed)UiDialog.Show(this,$"Đã lập đợt kiểm kê \"{roundName}\" (#{createdId}, {expectedCount} bản dự kiến) thành công.","Thành công",MessageBoxButtons.OK,MessageBoxIcon.Information);
            if(!IsDisposed&&createdId>0)StepChangeRequested?.Invoke(2);
        });
        Button("Tải đợt",()=>LoadRounds());
        rounds.CellDoubleClick+=async(_,e)=>{if(e.RowIndex>=0)await Run(OpenSelectedRoundAsync);};
        Button("Bắt đầu kiểm",()=>Action("DANG_KIEM"));Button("Chốt kiểm kê",()=>Action("HOAN_TAT"));Button("Hủy đợt",()=>Action("HUY"));
        Bar.Controls.Add(barcode);Bar.Controls.Add(damaged);Button("Ghi nhận quét",Scan);barcode.KeyDown+=async(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await Run(Scan);}};
        Button("Xuất toàn bộ đợt",async()=>{Require();var all=new List<string?[]>();TableResult page;int pageOffset=0;do{page=await Api.CallAsync<TableResult>("TV2_STOCK_DETAIL",new StocktakeQuery(currentId!.Value,pageOffset),Session);all.AddRange(page.Dong);pageOffset+=100;}while(page.Dong.Length==100);Export(new(page.Cot,all.ToArray()),"Kiem_ke_"+currentId,$"Đợt {currentId}, xuất {DateTime.Now:dd/MM/yyyy HH:mm}");});
        Content.Controls.Add(new Label{Dock=DockStyle.Bottom,Height=45,Text="Lập danh sách chụp vị trí dự kiến; sách đang mượn/thanh lý được loại. Chọn vị trí thực tế trước khi quét.\nChốt đánh dấu dòng chưa kiểm là thiếu, không tự đổi trạng thái sách. Đợt đã chốt/hủy không thể quét lại."});
        Shown+=async(_,_)=>await Run(()=>LoadRounds());
        ConfigureRefresh(()=>Run(async()=>
        {
            cachedLocations=null;
            await LoadRounds(keepPage:true);
            if(currentId is not null)
            {
                await LoadDetail(keepPage:true);
                if(UiStep>1)StepChangeRequested?.Invoke(StepForState(currentRoundState));
            }
        }));
    }
    internal void SetWizardStep(int step) => UiStep=Math.Clamp(step,1,4);
    internal static int StepForState(string state) => state switch{"DU_KIEN"=>2,"DANG_KIEM"=>3,"HOAN_TAT" or "HUY"=>4,_=>2};
    internal string BuildRoundSummaryText()
    {
        if(currentId is null)return "Chưa chọn đợt kiểm kê.";
        var stateLabel=UiText.Display(string.IsNullOrEmpty(currentRoundState)?"DU_KIEN":currentRoundState);
        return currentRoundState switch
        {
            "DU_KIEN"=>$"Đợt #{currentId} · {currentRoundName} · Trạng thái: {stateLabel} · {totalDetailRows} bản dự kiến",
            "DANG_KIEM"=>$"Đợt #{currentId} · {currentRoundName} · Trạng thái: {stateLabel} · Đã kiểm {checkedDetailRows} / {totalDetailRows} dòng",
            "HOAN_TAT"=>$"Đợt #{currentId} · {currentRoundName} · Trạng thái: {stateLabel} · {totalDetailRows} dòng · Thiếu: {missingDetailRows}",
            _=>$"Đợt #{currentId} · {currentRoundName} · Trạng thái: {stateLabel} · {totalDetailRows} dòng"
        };
    }
    internal Task OpenSelectedRoundFromUiAsync() => Run(OpenSelectedRoundAsync);
    private async Task OpenSelectedRoundAsync()
    {
        var row=rounds.CurrentRow??throw new InvalidOperationException("Chọn một đợt kiểm kê trong danh sách hoặc lập đợt mới trước khi tiếp tục.");
        if(!int.TryParse(row.Cells["IdKiemKe"].Value?.ToString(),out var id))
            throw new InvalidOperationException("Không đọc được mã đợt kiểm kê đã chọn.");
        currentId=id;
        currentRoundName=row.Cells["TenKiemKe"].Value?.ToString()??$"Đợt #{id}";
        currentRoundState=row.Cells["TrangThai"].Value?.ToString()??"DU_KIEM";
        await LoadDetail();
        LocationStateChanged?.Invoke();
        StepChangeRequested?.Invoke(StepForState(currentRoundState));
    }
    private void SelectRoundRow(int roundId)
    {
        foreach(DataGridViewRow row in rounds.Rows)
        {
            if(int.TryParse(row.Cells["IdKiemKe"].Value?.ToString(),out var id)&&id==roundId)
            {
                UiGridSelection.MarkExplicit(rounds);
                row.Selected=true;
                if(row.Cells.Count>0)rounds.CurrentCell=row.Cells[0];
                break;
            }
        }
    }
    private Button PickerButton(string label,Action action)
    {
        var b=new Button{Text=label,AutoSize=true,Height=36};
        b.Click+=(_,_)=>action();
        Bar.Controls.Add(b);
        return b;
    }
    private static string FormatLocation(StorageLocationItem loc)=>$"Dãy {loc.DayKe} · Ngăn {loc.Ngan}";
    private void SetActualLocation(StorageLocationItem? loc,bool syncText=true)
    {
        actualLocation=loc;
        if(syncText)actualLocationDropdown.SetTextSilently(loc is null?"":FormatLocation(loc));
        LocationStateChanged?.Invoke();
    }
    private async Task<UiDropdownOption[]?> ProvideActualLocationOptionsAsync(string query)
    {
        try
        {
            if(cachedLocations is null)
            {
                var all=new List<StorageLocationItem>();
                int off=0;
                while(all.Count<2000)
                {
                    var chunk=await Api.CallAsync<StorageLocationItem[]>("TV2_LOCATION_LIST",new CatalogQuery("",off),Session);
                    all.AddRange(chunk);
                    if(chunk.Length<100)break;
                    off+=100;
                }
                if(IsDisposed)return null;
                cachedLocations=all.OrderBy(l=>l.IdViTri).ToArray();
            }
            var q=query.Trim();
            if(actualLocation is not null&&string.Equals(q,FormatLocation(actualLocation),StringComparison.OrdinalIgnoreCase))q="";
            var matches=q.Length==0
                ?cachedLocations
                :cachedLocations.Where(l=>
                    FormatLocation(l).Contains(q,StringComparison.OrdinalIgnoreCase)
                    ||l.DayKe.Contains(q,StringComparison.OrdinalIgnoreCase)
                    ||l.Ngan.Contains(q,StringComparison.OrdinalIgnoreCase)).ToArray();
            return matches.Select(l=>new UiDropdownOption(FormatLocation(l),FormatLocation(l),l)).ToArray();
        }
        catch(Exception ex) when(ex is InvalidOperationException or IOException or SocketException or JsonException or OperationCanceledException)
        {
            if(!IsDisposed)Status.Text="Chưa tải được danh sách vị trí: "+ex.Message;
            return Array.Empty<UiDropdownOption>();
        }
    }
    private void Require(){if(currentId is null)throw new InvalidOperationException("Chọn một đợt kiểm kê trước.");}
    private async Task LoadRounds(bool keepPage=false)
    {
        var table=await FetchAll(off=>Api.CallAsync<TableResult>("TV2_STOCK_LIST",new CatalogQuery("",off),Session));
        roundsPager.SetTable(table,resetPage:!keepPage);
        if(currentId is not null)
        {
            int idIdx=Array.IndexOf(table.Cot,"IdKiemKe");
            int nameIdx=Array.IndexOf(table.Cot,"TenKiemKe");
            int stateIdx=Array.IndexOf(table.Cot,"TrangThai");
            var matched=idIdx>=0?table.Dong.FirstOrDefault(r=>int.TryParse(r[idIdx],out var id)&&id==currentId.Value):null;
            if(matched is not null)
            {
                if(nameIdx>=0)currentRoundName=matched[nameIdx]??currentRoundName;
                if(stateIdx>=0)currentRoundState=matched[stateIdx]??currentRoundState;
            }
            SelectRoundRow(currentId.Value);
        }
        Status.Text=$"{table.Dong.Length} đợt · tối đa 5 dòng/trang. Chọn một đợt rồi bấm Tiếp tục.";
        LocationStateChanged?.Invoke();
    }
    private async Task LoadDetail(bool keepPage=false)
    {
        Require();
        var table=await FetchAll(off=>Api.CallAsync<TableResult>("TV2_STOCK_DETAIL",new StocktakeQuery(currentId!.Value,off),Session));
        detailsPager.SetTable(table,resetPage:!keepPage);
        int resultIdx=Array.IndexOf(table.Cot,"KetQua");
        totalDetailRows=table.Dong.Length;
        checkedDetailRows=resultIdx<0?0:table.Dong.Count(r=>!string.Equals(r[resultIdx],"CHUA_KIEM",StringComparison.OrdinalIgnoreCase));
        missingDetailRows=resultIdx<0?0:table.Dong.Count(r=>string.Equals(r[resultIdx],"THIEU",StringComparison.OrdinalIgnoreCase));
        Status.Text=$"Đợt {currentId}, {table.Dong.Length} dòng · tối đa 5 dòng/trang";
        LocationStateChanged?.Invoke();
    }
    private static async Task<TableResult> FetchAll(Func<int,Task<TableResult>> fetch)
    {
        string[] cols=Array.Empty<string>();var rows=new List<string?[]>();int off=0;
        while(rows.Count<2000){var page=await fetch(off);cols=page.Cot;rows.AddRange(page.Dong);if(page.Dong.Length<100)break;off+=100;}
        return new(cols,rows.ToArray());
    }
    private async Task Action(string state)
    {
        Require();
        var stateLabel=state switch{"DANG_KIEM"=>"Đang kiểm","HOAN_TAT"=>"Hoàn tất","HUY"=>"Đã hủy",_=>state};
        if(UiDialog.Show(this,$"Xác nhận chuyển đợt kiểm kê #{currentId} sang trạng thái \"{stateLabel}\"?", "Kiểm kê",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        await Api.CallAsync<object>("TV2_STOCK_ACTION",new StocktakeAction(currentId!.Value,state),Session);
        currentRoundState=state;
        await LoadRounds(keepPage:true);await LoadDetail(keepPage:true);
        LocationStateChanged?.Invoke();
        if(!IsDisposed)UiDialog.Show(this,$"Đã chuyển đợt kiểm kê #{currentId} sang trạng thái \"{stateLabel}\" thành công.","Thành công",MessageBoxButtons.OK,MessageBoxIcon.Information);
        if(!IsDisposed)StepChangeRequested?.Invoke(StepForState(state));
    }
    private async Task Scan()
    {
        Require();
        if(currentRoundState!="DANG_KIEM")throw new InvalidOperationException("Chỉ quét khi đợt đang ở trạng thái Đang kiểm.");
        var targetLocation=actualLocation??location;
        if(targetLocation is null)throw new InvalidOperationException("Chọn dãy kệ/ngăn thực tế trước khi quét.");
        var scanned=barcode.Text.Trim();
        await Api.CallAsync<object>("TV2_STOCK_SCAN",new StocktakeScan(currentId!.Value,barcode.Text,targetLocation.IdViTri,damaged.Checked),Session);
        barcode.Clear();damaged.Checked=false;await LoadDetail(keepPage:true);
        if(!IsDisposed)UiDialog.Show(this,$"Đã ghi nhận kiểm kê mã \"{scanned}\" tại {FormatLocation(targetLocation)}.","Thành công",MessageBoxButtons.OK,MessageBoxIcon.Information);
        barcode.Focus();
    }
}
