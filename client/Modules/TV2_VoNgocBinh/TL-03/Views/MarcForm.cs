using System.ComponentModel;
namespace ThuVienDAU.Catalog;
public sealed partial class MarcForm : WorkForm
{
    private readonly DataGridView grid=Grid(true);
    private readonly TextBox leader=new(){Width=240,MaxLength=24,Text="00000nam a2200000   4500"};
    private static TitleItem? _stagedTitle;
    public static void StageTitle(TitleItem title) => _stagedTitle = title;
    private MarcItem? item;private TitleItem? title;
    private BindingList<MarcLine> rows=new();
    public MarcForm(string session):base(session,"TL-03 · Biên mục MARC21")
    {
        Content.Controls.Add(grid);Bar.Controls.Add(new Label{Text="Leader",AutoSize=true,Padding=new Padding(0,9,0,0)});Bar.Controls.Add(leader);
        Button("Chọn tài liệu",async()=>{var t=ChooseTitle();if(t is not null){title=t;await LoadRecord();}});
        Button("Tải lại",LoadRecord);Button("Mẫu cơ bản",()=>{Template();return Task.CompletedTask;});
        Button("Nhập từ file",()=>{ImportFromFile();return Task.CompletedTask;});
        Button("Thêm dòng",()=>{rows.Add(new(){Nhom=rows.Count==0?1:rows.Max(x=>x.Nhom)+1});return Task.CompletedTask;});
        Button("Dòng lên",()=>{MoveLine(-1);return Task.CompletedTask;});Button("Dòng xuống",()=>{MoveLine(1);return Task.CompletedTask;});
        Button("Lưu nháp",async()=>{await SaveCoreAsync();if(!IsDisposed)UiDialog.Show(this,"Đã lưu nháp biểu ghi MARC21 thành công.\nBấm 'Kiểm tra biểu ghi' để xác thực cấu trúc chuẩn và chốt hồ sơ.","Thành công",MessageBoxButtons.OK,MessageBoxIcon.Information);});
        Button("Kiểm tra/chốt",async()=>
        {
            if(item is null)throw new InvalidOperationException("Chọn đầu tài liệu trước.");
            FlushRequested?.Invoke();
            grid.EndEdit();
            if(item.PhienBan==0||Dirty())await SaveCoreAsync();
            item=await Api.CallAsync<MarcItem>("TV2_MARC_CHECK",new MarcCheck(item!.IdDauTaiLieu,item.PhienBan,item.PhienBanHoSo),Session);
            await LoadRecord();
            if(!IsDisposed)UiDialog.Show(this,$"Kiểm tra và chốt biểu ghi MARC21 thành công! (Phiên #{item.PhienBan})\n• Đã chuyển trạng thái: ĐÃ KIỂM TRA\n• Đã đồng bộ nhan đề (245$a) vào hồ sơ Đầu tài liệu\n• Đã tính vào số liệu 'MARC đã kiểm' trên Báo cáo kho.","Thành công",MessageBoxButtons.OK,MessageBoxIcon.Information);
        });
        var hint=new Label{Dock=DockStyle.Bottom,Height=54,Text="Mỗi nhóm = một lần xuất hiện trường. Trường con cùng nhóm ở các dòng liên tiếp; giữ nguyên thứ tự.\n082: chỉ thị 1 = 1 (rút gọn), $a khớp DDC đã xác nhận, $2 = 23. Delete để bỏ dòng; trường điều khiển không có trường con."};Content.Controls.Add(hint);
        ConfigureRefresh(async()=>{if(title is not null)await Run(LoadRecord);},()=>title is not null&&(grid.IsCurrentCellDirty||Dirty()));
        Shown+=async(_,__)=>await LoadStagedTitleAsync();
        VisibleChanged+=async(_,__)=>{if(Visible&&_stagedTitle is not null)await LoadStagedTitleAsync();};
    }
    private async Task LoadStagedTitleAsync()
    {
        if(_stagedTitle is not { } staged||IsDisposed)return;
        _stagedTitle=null;
        title=staged;
        await Run(LoadRecord);
    }
    private bool Dirty()=>item is null||leader.Text!=item.DauBieuMARC||!System.Text.Json.JsonElement.DeepEquals(MarcEditorCodec.Encode(rows),item.Truong);
    private void BindRows(List<MarcLine> source)
    {
        rows=new(source);
        grid.DataSource=rows;
        if(grid.Columns[nameof(MarcLine.NoiDung)] is DataGridViewColumn column)column.AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;
    }
    private async Task LoadRecord()
    {
        if(title is null)throw new InvalidOperationException("Chọn đầu tài liệu trước.");
        item=await Api.CallAsync<MarcItem>("TV2_MARC_GET",new TitleQuery(title.IdDauTaiLieu),Session);
        leader.Text=item.DauBieuMARC;
        BindRows(MarcEditorCodec.Decode(item.Truong));
        Status.Text=$"#{title.IdDauTaiLieu} · {title.NhanDe} · {item.TrangThai} · phiên {item.PhienBan}. Thay đổi hồ sơ đầu tài liệu cần kiểm MARC lại.";
    }
    private void Template()
    {
        if(title is null)throw new InvalidOperationException("Chọn đầu tài liệu trước.");if(rows.Count>0&&UiDialog.Show(this,"Thay nội dung đang nhập bằng mẫu mới?","Mẫu MARC",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        var list=new List<MarcLine>{new(){Nhom=1,NhanTruong="001",ChiThi1=" ",ChiThi2=" ",MaTruongCon="",NoiDung="DAU-"+title.IdDauTaiLieu},new(){Nhom=2,NhanTruong="005",ChiThi1=" ",ChiThi2=" ",MaTruongCon="",NoiDung=DateTime.UtcNow.ToString("yyyyMMddHHmmss.0")},new(){Nhom=3,NhanTruong="008",ChiThi1=" ",ChiThi2=" ",MaTruongCon="",NoiDung=new string(' ',40)},new(){Nhom=4,NhanTruong="245",NoiDung=title.NhanDe}};
        if(title.MaDDC is not null){list.Add(new(){Nhom=5,NhanTruong="082",ChiThi1="1",ChiThi2="4",MaTruongCon="a",NoiDung=title.MaDDC});list.Add(new(){Nhom=5,NhanTruong="082",ChiThi1="1",ChiThi2="4",MaTruongCon="2",NoiDung="23"});}
        BindRows(list);Status.Text="Mẫu là nháp, cần điền 008 và thông tin từ tài liệu thực tế trước khi kiểm.";
    }
    private void ImportFromFile()
    {
        if(title is null)throw new InvalidOperationException("Chọn đầu tài liệu trước.");
        if(rows.Count>0&&UiDialog.Show(this,"Thay nội dung biểu ghi hiện tại bằng dữ liệu từ tệp MARC21?","Nhập tệp MARC21",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        using var open=new OpenFileDialog{Title="Chọn tệp biểu ghi MARC21",Filter="Tệp MARC21 (*.mrc;*.txt;*.mrk)|*.mrc;*.txt;*.mrk|Tất cả tệp (*.*)|*.*"};
        if(open.ShowDialog(this)!=DialogResult.OK)return;
        var imported=ParseImportFile(open.FileName);
        if(!IsDisposed)UiDialog.Show(this,$"Đã nạp biểu ghi MARC21 từ tệp \"{Path.GetFileName(open.FileName)}\" ({imported.FieldCount} trường, {imported.Lines.Count} dòng).\nKiểm tra lại thông tin rồi bấm 'Lưu nháp' hoặc 'Kiểm tra biểu ghi'.","Nhập tệp MARC21",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    public MarcImportData ParseImportFile(string path)
    {
        if(title is null)throw new InvalidOperationException("Chọn đầu tài liệu trước.");
        var imported=MarcFileImporter.ParseFile(path,title.MaDDC);
        leader.Text=imported.Leader;
        BindRows(imported.Lines);
        Status.Text=$"Đã nhập {imported.FieldCount} trường từ tệp \"{Path.GetFileName(path)}\" (chưa lưu).";
        return imported;
    }
    private void MoveLine(int step){grid.EndEdit();var i=grid.CurrentRow?.Index??-1;var target=i+step;if(i<0||target<0||target>=rows.Count)return;var row=rows[i];rows.RemoveAt(i);rows.Insert(target,row);grid.CurrentCell=grid.Rows[target].Cells[0];}
    private async Task SaveCoreAsync(){if(item is null)throw new InvalidOperationException("Chọn đầu tài liệu trước.");FlushRequested?.Invoke();grid.EndEdit();item=await Api.CallAsync<MarcItem>("TV2_MARC_SAVE",item with{DauBieuMARC=leader.Text,Truong=MarcEditorCodec.Encode(rows)},Session);await LoadRecord();}
}
