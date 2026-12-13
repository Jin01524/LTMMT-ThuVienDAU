using System.Text.Json;

namespace ThuVienDAU.Presentation;

internal static class PolicyView
{
    public static Control Create(TextBox source)
    {
        TextBox Value()=>new(){ReadOnly=true,Text="Chưa tải"};
        var studentLimit=Value();var studentDays=Value();var staffLimit=Value();var staffDays=Value();
        var fee=Ui.Label("Chưa tải cấu hình nghiệp vụ.",13,false,70);var hours=Ui.Label("",13,false,64);
        void Refresh()
        {
            try
            {
                using var doc=JsonDocument.Parse(source.Text);var root=doc.RootElement;var borrow=root.GetProperty("Muon");var student=borrow.GetProperty("SinhVien");var staff=borrow.GetProperty("CanBoGiangVien");
                studentLimit.Text=student.GetProperty("SoDauSachToiDa").ToString();studentDays.Text=student.GetProperty("SoNgayMuon").ToString();staffLimit.Text=staff.GetProperty("SoDauSachToiDa").ToString();staffDays.Text=staff.GetProperty("SoNgayMuon").ToString();
                var compensation=root.GetProperty("BoiThuong");
                var studyInfo=borrow.TryGetProperty("HocTapNghienCuu",out var study)
                    ? $"Học tập / nghiên cứu (1 học kỳ): {study.GetProperty("ThoiHanMacDinhThang")}–{study.GetProperty("ThoiHanToiDaThang")} tháng."
                    : "Học tập / nghiên cứu (1 học kỳ): 4–5 tháng.";
                fee.Text=$"Sinh viên quá hạn: {student.GetProperty("MucPhatNgay").GetInt32():N0} đồng/ngày/cuốn, loại ngày được miễn. {studyInfo}\nĐền tiền: {compensation.GetProperty("HeSoGiaBia")} lần giá sách; đền sách: thêm {compensation.GetProperty("PhiKyThuatDenSach").GetInt32():N0} đồng phí kỹ thuật.";
                var opening=root.GetProperty("ThoiGianMoCua");
                string Sessions(string key,string fallback){
                    if(!opening.TryGetProperty(key,out var arr)&&!opening.TryGetProperty(fallback,out arr))return "Đóng cửa";
                    var list=arr.EnumerateArray().Select(a=>string.Join(" – ",a.EnumerateArray().Select(v=>v.GetString()))).ToArray();
                    return list.Length==0?"Đóng cửa":string.Join(", ",list);
                }
                var mon=Sessions("ThuHai","ThuHaiDenThuSau");
                var sameWeekdays=new[]{"ThuBa","ThuTu","ThuNam","ThuSau"}.All(k=>Sessions(k,"ThuHaiDenThuSau")==mon);
                var weekPart=sameWeekdays?$"Thứ Hai–thứ Sáu: {mon}":$"T2: {mon}; T3: {Sessions("ThuBa","ThuHaiDenThuSau")}; T4: {Sessions("ThuTu","ThuHaiDenThuSau")}; T5: {Sessions("ThuNam","ThuHaiDenThuSau")}; T6: {Sessions("ThuSau","ThuHaiDenThuSau")}";
                hours.Text=$"{weekPart}.\nThứ Bảy: {Sessions("ThuBay","ThuBay")}. Chủ nhật: {Sessions("ChuNhat","ChuNhat")}; ngừng mượn trước giờ đóng {borrow.GetProperty("SoPhutNgungTruocDongCua")} phút.";
            }
            catch(JsonException){fee.Text="Chưa tải cấu hình nghiệp vụ.";}
            catch(KeyNotFoundException){fee.Text="Một số quy tắc chưa được máy chủ cung cấp đầy đủ.";}
        }
        source.TextChanged+=(_,_)=>Refresh();Refresh();
        return Ui.Stack(new UiColumns(Ui.Field("Sinh viên: số nhan đề tối đa",studentLimit),Ui.Field("Sinh viên: thời hạn mượn (ngày)",studentDays)),new UiColumns(Ui.Field("Cán bộ: số nhan đề tối đa",staffLimit),Ui.Field("Cán bộ: thời hạn mượn (ngày)",staffDays)),fee,hours,Ui.Note("Gia hạn: chọn hạn mới và xác nhận điều kiện tại quầy; chưa áp số lần/ngày cố định."));
    }
}
