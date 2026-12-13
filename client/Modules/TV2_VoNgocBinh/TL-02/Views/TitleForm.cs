namespace ThuVienDAU.Catalog;
public sealed class TitleForm(string session,bool readOnly=false) : CatalogListForm<TitleItem>(session,readOnly?"TL-02 · Tra cứu đầu tài liệu":"TL-02 · Đầu tài liệu","TV2_TITLE_LIST","TV2_TITLE_SAVE",readOnly)
{
    private DdcItem[]? cachedDdc;

    protected override TitleItem? EditItem(TitleItem? item)
    {
        using var form=new CatalogEditor(item is null?"Thêm đầu tài liệu":"Sửa đầu tài liệu #"+item.IdDauTaiLieu);

        var title=form.TextField("Nhan đề",item?.NhanDe,500);
        var type=form.Choice("Loại tài liệu",item?.LoaiTaiLieu??"SACH","SACH","DO_AN","LUAN_VAN","KHAC");
        var status=form.Choice("Trạng thái phân loại",item?.TrangThaiPhanLoai??"CHUA_PHAN_LOAI","CHUA_PHAN_LOAI","DU_KIEN","DA_XAC_NHAN");

        async Task<DdcItem[]?> EnsureDdcAsync()
        {
            if(cachedDdc is not null)return cachedDdc;
            try { cachedDdc=await Controller.CallAsync<DdcItem[]>("TV2_DDC_LIST",new CatalogQuery(),Session); }
            catch(Exception ex) when(ex is InvalidOperationException or IOException or System.Net.Sockets.SocketException or OperationCanceledException or System.Text.Json.JsonException)
            { if(!form.IsDisposed) UiDialog.Show(form,ex.Message,"Danh mục DDC",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
            return cachedDdc;
        }

        TextBox code=null!,position=null!;
        UiSearchDropdown codeDropdown=null!,positionDropdown=null!;

        async Task<UiDropdownOption[]?> ProvideDdcOptionsAsync(string query)
        {
            var list=await EnsureDdcAsync();
            if(list is null||form.IsDisposed)return null;
            return CatalogEditor.FilterDdcOptions(
                list,query,"(Để trống mã DDC)",
                d=>$"{d.MaDDC} · {d.TenMuc} ({(d.DaDoiChieu?"Đã đối chiếu":"Chưa đối chiếu")})",
                attachTag:true);
        }

        async Task<UiDropdownOption[]?> ProvidePositionOptionsAsync(string query)
        {
            var list=await EnsureDdcAsync();
            if(list is null||form.IsDisposed)return null;
            var selectedCode=code.Text.Trim();
            var q=query.Trim();
            var candidates=list
                .Where(d=>selectedCode.Length==0||string.Equals(d.MaDDC,selectedCode,StringComparison.OrdinalIgnoreCase))
                .Select(d=>(d.MaDDC,Pos:ResolveDdcPosition(d)))
                .Concat(list.Where(d=>!string.Equals(d.MaDDC,selectedCode,StringComparison.OrdinalIgnoreCase)).Select(d=>(d.MaDDC,Pos:ResolveDdcPosition(d))))
                .DistinctBy(x=>x.Pos)
                .Where(x=>q.Length==0||x.Pos.Contains(q,StringComparison.OrdinalIgnoreCase)||x.MaDDC.Contains(q,StringComparison.OrdinalIgnoreCase))
                .ToArray();
            var items=new List<UiDropdownOption>();
            if(q.Length==0)items.Add(new("","(Để trống vị trí tra)"));
            foreach(var (ddcCode,pos) in candidates)
                items.Add(new(pos,$"{pos} · ({ddcCode})"));
            return [..items];
        }

        void PromoteFromUncategorized()
        {
            if(status.SelectedItem?.ToString()=="CHUA_PHAN_LOAI")
                status.SelectedItem="DU_KIEN";
        }

        (code,codeDropdown)=form.SearchDropdownField(
            "Mã DDC",item?.MaDDC,64,"Nhập hoặc chọn mã DDC (vd: 7)",
            ProvideDdcOptionsAsync,
            opt=>
            {
                if(opt.Tag is DdcItem picked)
                {
                    positionDropdown.SetTextSilently(ResolveDdcPosition(picked));
                    PromoteFromUncategorized();
                }
                else if(string.IsNullOrWhiteSpace(opt.Value))
                {
                    positionDropdown.SetTextSilently("");
                }
            },
            raw=>
            {
                var q=raw.Trim();
                if(q.Length==0){positionDropdown.SetTextSilently("");return;}
                PromoteFromUncategorized();
                var exact=cachedDdc?.FirstOrDefault(d=>string.Equals(d.MaDDC,q,StringComparison.OrdinalIgnoreCase));
                positionDropdown.SetTextSilently(exact is not null?ResolveDdcPosition(exact):"");
            });

        (position,positionDropdown)=form.SearchDropdownField(
            "Vị trí tra DDC",item?.ViTriTraDDC,150,"Tự điền theo DDC hoặc nhập/chọn từ danh sách",
            ProvidePositionOptionsAsync,
            opt=>{if(!string.IsNullOrWhiteSpace(opt.Value))PromoteFromUncategorized();},
            raw=>{if(!string.IsNullOrWhiteSpace(raw))PromoteFromUncategorized();});

        var visible=form.Check("Hiển thị hồ sơ nội bộ",item?.DangHienThi??true);

        void SyncStatusState()
        {
            if(status.SelectedItem?.ToString()=="CHUA_PHAN_LOAI")
            {
                codeDropdown.SetTextSilently("");
                positionDropdown.SetTextSilently("");
            }
        }
        status.SelectedIndexChanged+=(_,_)=>SyncStatusState();
        SyncStatusState();

        form.Hint("Mặc định Chưa phân loại; bấm hoặc gõ vào Mã DDC sẽ tự chuyển sang Dự kiến và tự điền Vị trí tra DDC. Chọn lại Chưa phân loại sẽ xóa trống ô DDC.");
        form.ValidateOnSave(()=>
        {
            if(string.IsNullOrWhiteSpace(title.Text))return "Nhập nhan đề tài liệu.";
            var st=status.SelectedItem?.ToString();
            if(st=="CHUA_PHAN_LOAI"&&(!string.IsNullOrWhiteSpace(code.Text)||!string.IsNullOrWhiteSpace(position.Text)))
                return "Chưa phân loại phải để trống mã DDC và vị trí tra.";
            if(st is "DU_KIEN" or "DA_XAC_NHAN")
            {
                if(string.IsNullOrWhiteSpace(code.Text))return "Chọn hoặc nhập mã DDC cho tài liệu đang hoặc đã phân loại.";
                if(cachedDdc is not null&&!cachedDdc.Any(d=>string.Equals(d.MaDDC,code.Text.Trim(),StringComparison.OrdinalIgnoreCase)))
                    return "Mã DDC chưa có trong danh mục DDC23. Chọn một mục từ danh sách gợi ý.";
            }
            if(st=="DA_XAC_NHAN" && string.IsNullOrWhiteSpace(position.Text))return "Chọn vị trí tra DDC khi xác nhận phân loại.";
            return null;
        });
        if(form.ShowDialog(this)!=DialogResult.OK)return null;
        return new(item?.IdDauTaiLieu??0,title.Text,type.SelectedItem!.ToString()!,code.Text,status.SelectedItem!.ToString()!,position.Text,visible.Checked,item?.PhienBan??0);
    }

    private static string ResolveDdcPosition(DdcItem item)
    {
        if(!string.IsNullOrWhiteSpace(item.ViTriTraBanIn))return item.ViTriTraBanIn.Trim();
        var fallback=$"DDC23 · {item.MaDDC} · {item.TenMuc}";
        return fallback.Length<=150?fallback:fallback[..150];
    }

    protected override async Task<bool> OnSavedAsync(TitleItem saved, bool isNew)
    {
        var actionText=isNew?"Đã thêm mới":"Đã cập nhật";
        if(UiDialog.Show(this,$"{actionText} đầu tài liệu #{saved.IdDauTaiLieu}: \"{saved.NhanDe}\" thành công.\n\nBạn có muốn chuyển ngay sang cửa sổ Biên mục thư mục (MARC21) để kiểm tra biểu ghi không?","Thành công · Kiểm tra biểu ghi",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)
        {
            MarcForm.StageTitle(saved);
            if(TopLevelControl is ThuVienDAU.Forms.MainForm)ThuVienDAU.Presentation.NativeLayouts.Navigate(this,"marc");
            else{using var marc=new MarcForm(Session);marc.ShowDialog(this);}
        }
        await Task.CompletedTask;
        return true;
    }
}
