namespace ThuVienDAU.Catalog;
public sealed partial class MarcForm
{
    internal event Action? FlushRequested;
    internal void RequestFlush()=>FlushRequested?.Invoke();
    internal bool UiHasRecord => item is not null;
    internal bool UiIsChecked => item is not null && item.TrangThai=="DA_KIEM_TRA" && item.PhienBanDauTaiLieu==item.PhienBanHoSo;
    internal string UiRecordSummary => item is null
        ? "Trạng thái: Chưa chọn đầu tài liệu — bấm 'Chọn đầu tài liệu' để bắt đầu."
        : item.PhienBan==0
            ? $"Trạng thái: Đầu tài liệu #{title?.IdDauTaiLieu} ({title?.NhanDe}) · Chưa có biểu ghi đã lưu (bấm 'Tạo mẫu thư mục' rồi lưu)."
            : UiIsChecked
                ? $"● ĐÃ KIỂM TRA & CHỐT (Phiên #{item.PhienBan}) · Đầu tài liệu #{title?.IdDauTaiLieu}: {title?.NhanDe}"
                : item.TrangThai=="DA_KIEM_TRA"
                    ? $"● CẦN KIỂM TRA LẠI · Hồ sơ đầu tài liệu #{title?.IdDauTaiLieu} đã thay đổi sau lần chốt trước."
                    : $"● BẢN NHÁP (Phiên #{item.PhienBan}) · Chưa chốt kiểm tra — bấm 'Kiểm tra biểu ghi' ở góc dưới để hoàn tất.";
    internal string? UiDdc => title?.MaDDC;
    internal string UiValue(string tag,string sub) => rows.FirstOrDefault(x=>x.NhanTruong==tag&&x.MaTruongCon==sub)?.NoiDung??"";
    internal void UiSetValue(string tag,string sub,string value)
    {
        if(item is null)return;
        var existing=rows.FirstOrDefault(x=>x.NhanTruong==tag&&x.MaTruongCon==sub);
        if(existing is not null){existing.NoiDung=value;return;}
        if(string.IsNullOrEmpty(value))return;
        var last=rows.LastOrDefault(x=>x.NhanTruong==tag);
        var line=new MarcLine{Nhom=last?.Nhom??(rows.Count==0?1:rows.Max(x=>x.Nhom)+1),NhanTruong=tag,MaTruongCon=sub,ChiThi1=last?.ChiThi1??(tag=="100"?"1":" "),ChiThi2=last?.ChiThi2??(tag=="264"?"1":" "),NoiDung=value};
        if(last is null)rows.Add(line);else rows.Insert(rows.IndexOf(last)+1,line);
    }
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"marc",new Dictionary<string,Control>{{"grid",grid},{"leader",leader},{"Status",Status}});
}
