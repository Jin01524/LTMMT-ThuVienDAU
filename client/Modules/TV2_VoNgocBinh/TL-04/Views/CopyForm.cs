using System.Globalization;
namespace ThuVienDAU.Catalog;
public sealed class CopyForm : CatalogListForm<CopyItem>
{
    private TitleItem? _lastEditedTitle;
    public CopyForm(string session,bool readOnly=false):base(session,readOnly?"TL-04 · Tra cứu bản sách":"TL-04 · Bản sách và vị trí kho","TV2_COPY_LIST","TV2_COPY_SAVE",readOnly)
    {
        Grid.DataBindingComplete+=(_,_)=>
        {
            foreach(var id in new[]{"IdBanTaiLieu","IdDauTaiLieu","IdViTri","MaVach"}) if(Grid.Columns[id] is DataGridViewColumn column)column.Visible=false;
            if(Grid.Columns["SoDangKyCaBiet"] is DataGridViewColumn codeCol)codeCol.HeaderText="Số ĐKCB";
            var index=0;foreach(var name in new[]{"SoDangKyCaBiet","NhanDe","DayKe","Ngan","KyHieuXepGia","TrangThai","TinhTrang","GiaBia","NgayNhap"}) if(Grid.Columns[name] is DataGridViewColumn column)column.DisplayIndex=index++;
            if(Grid.Columns["NhanDe"] is DataGridViewColumn title){title.AutoSizeMode=DataGridViewAutoSizeColumnMode.None;title.Width=260;}
            if(Grid.Columns["GiaBia"] is DataGridViewColumn price)price.DefaultCellStyle.Format="N0";
            if(Grid.Columns["NgayNhap"] is DataGridViewColumn date)date.DefaultCellStyle.Format="dd/MM/yyyy";
        };
        Grid.CellFormatting+=(_,e)=>
        {
            if(e.ColumnIndex<0||e.RowIndex<0)return;
            var prop=Grid.Columns[e.ColumnIndex].DataPropertyName;
            if(prop is not ("TrangThai" or "TinhTrang") || e.Value is not string code)return;
            e.Value=code switch {"DANG_XU_LY"=>"Đang xử lý","SAN_SANG"=>"Sẵn sàng","DANG_MUON"=>"Đang mượn","THAT_LAC"=>"Thất lạc","MAT"=>"Mất","THANH_LY"=>"Đã thanh lý","HU_HONG"=>"Hư hỏng","TOT"=>"Tốt","CU"=>"Cũ",_=>code};e.FormattingApplied=true;
        };
    }
    protected override CopyItem? EditItem(CopyItem? item)
    {
        if(item is not null && !new[]{"DANG_XU_LY","SAN_SANG","HU_HONG"}.Contains(item.TrangThai)){UiDialog.Show(this,"Bản sách đang mượn, mất/thất lạc hoặc thanh lý: xem trên danh sách; xử lý tại phân hệ tương ứng.");return null;}
        using var editor=new CatalogEditor(item is null?"Thêm bản sách":"Sửa bản sách · "+item.SoDangKyCaBiet){Height=740,Width=800};
        var titleId=item?.IdDauTaiLieu??0;int? locationId=item?.IdViTri;
        _lastEditedTitle=item is null?null:new TitleItem(item.IdDauTaiLieu,item.NhanDe,"SACH",null,"CHUA_PHAN_LOAI",null);
        if(item is not null)editor.TextField("Đầu tài liệu",item.NhanDe,500,true);
        else editor.Picker("Đầu tài liệu","",box=>
        {
            using var picker=new CatalogPicker<TitleItem>(Session,"TV2_TITLE_LIST","Chọn đầu tài liệu",("IdDauTaiLieu","Mã"),("NhanDe","Nhan đề"),("LoaiTaiLieu","Loại"),("MaDDC","DDC"));
            if(picker.ShowDialog(editor)==DialogResult.OK && picker.Selection is TitleItem title){titleId=title.IdDauTaiLieu;_lastEditedTitle=title;box.Text=title.NhanDe;}
        });
        if(item is not null) editor.TextField("Mã ĐKCB",item.SoDangKyCaBiet,120,true);
        editor.Picker("Dãy kệ / ngăn",item?.IdViTri is null?"":$"{item.DayKe} / {item.Ngan}",box=>
        {
            using var picker=new CatalogPicker<StorageLocationItem>(Session,"TV2_LOCATION_LIST","Chọn vị trí",("DayKe","Dãy kệ"),("Ngan","Ngăn"));
            if(picker.ShowDialog(editor)==DialogResult.OK && picker.Selection is StorageLocationItem location){locationId=location.IdViTri;box.Text=location.DayKe+" / "+location.Ngan;}
        },box=>{locationId=null;box.Text="";});
        var callNumber=editor.TextField("Ký hiệu xếp giá",item?.KyHieuXepGia,100);
        var state=editor.LabeledChoice("Trạng thái",item?.TrangThai??"DANG_XU_LY",new(){["DANG_XU_LY"]="Đang xử lý",["SAN_SANG"]="Sẵn sàng",["HU_HONG"]="Hư hỏng"});
        var condition=editor.LabeledChoice("Tình trạng",item?.TinhTrang??"TOT",new(){["TOT"]="Tốt",["CU"]="Cũ",["HU_HONG"]="Hư hỏng"});
        var price=editor.TextField("Giá bìa (đồng, có thể trống)",item?.GiaBia?.ToString("0",CultureInfo.InvariantCulture),15);
        Ui.MakeDottedNumberInput(price);
        var date=editor.DateField("Ngày nhập (bỏ chọn nếu trống)",item?.NgayNhap);
        editor.Hint(item is null
            ? "Mã ĐKCB được tự động sinh duy nhất khi lưu. Sẵn sàng cần vị trí và ký hiệu xếp giá. Giá nhập số đồng nguyên, ví dụ 120.000."
            : "Sẵn sàng cần vị trí và ký hiệu xếp giá. Giá nhập số đồng nguyên, ví dụ 120.000. Không chuyển đầu tài liệu đã gắn; không sửa khi còn khoản mượn mở.");
        decimal? amount=null;
        editor.ValidateOnSave(()=>
        {
            if(titleId<=0)return "Chọn đầu tài liệu trước.";
            amount=null;
            if(!string.IsNullOrWhiteSpace(price.Text)){var digits=new string(price.Text.Where(char.IsDigit).ToArray());if(digits.Length==0||!decimal.TryParse(digits,NumberStyles.None,CultureInfo.InvariantCulture,out var value))return "Giá bìa chỉ gồm chữ số.";amount=value;}
            if(((CatalogChoice)state.SelectedItem!).Code=="SAN_SANG" && (locationId is null || string.IsNullOrWhiteSpace(callNumber.Text) || ((CatalogChoice)condition.SelectedItem!).Code=="HU_HONG"))return "Sẵn sàng cần vị trí, ký hiệu xếp giá và sách không hư hỏng.";
            if(((CatalogChoice)state.SelectedItem!).Code=="HU_HONG" && ((CatalogChoice)condition.SelectedItem!).Code!="HU_HONG")return "Chọn tình trạng hư hỏng tương ứng.";
            return null;
        });
        if(editor.ShowDialog(this)!=DialogResult.OK)return null;
        return new(item?.IdBanTaiLieu??0,titleId,item?.SoDangKyCaBiet??"",item?.MaVach??"",locationId,callNumber.Text,((CatalogChoice)state.SelectedItem!).Code,((CatalogChoice)condition.SelectedItem!).Code,amount,date.Checked?DateOnly.FromDateTime(date.Value):null,Revision:item?.Revision??"");
    }

    protected override async Task<bool> HandleSaveErrorAsync(CopyItem attempted, Exception ex)
    {
        if(!ex.Message.Contains("MARC21",StringComparison.OrdinalIgnoreCase))return false;
        if(UiDialog.Show(this,ex.Message+"\n\nBạn có muốn chuyển ngay sang cửa sổ Biên mục thư mục (MARC21) để kiểm tra biểu ghi không?","Cần kiểm tra biểu ghi MARC21",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)
            return true;
        TitleItem? target=_lastEditedTitle is { } cached && cached.IdDauTaiLieu==attempted.IdDauTaiLieu ? cached : null;
        if(target is null)
        {
            try
            {
                var found=await Controller.CallAsync<TitleItem[]>("TV2_TITLE_LIST",new CatalogQuery(attempted.IdDauTaiLieu.ToString()),Session);
                target=found.FirstOrDefault(t=>t.IdDauTaiLieu==attempted.IdDauTaiLieu);
            }
            catch { }
        }
        if(target is not null)MarcForm.StageTitle(target);
        if(TopLevelControl is ThuVienDAU.Forms.MainForm)ThuVienDAU.Presentation.NativeLayouts.Navigate(this,"marc");
        else{using var marc=new MarcForm(Session);marc.ShowDialog(this);}
        return true;
    }
}
