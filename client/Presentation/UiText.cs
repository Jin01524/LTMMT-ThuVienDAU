namespace ThuVienDAU.Presentation;

public static class UiText
{
    public static readonly IReadOnlyDictionary<string, string> Codes = new Dictionary<string, string>
    {
        ["THU_THU"]="Thủ thư",["BIEN_MUC"]="Biên mục",["QUAN_LY_THU_VIEN"]="Quản lý thư viện",["QUAN_TRI"]="Quản trị hệ thống",["DOC_GIA"]="Độc giả",
        ["SINH_VIEN"]="Sinh viên",["CAN_BO"]="Cán bộ",["GIANG_VIEN"]="Giảng viên",["TRO_GIANG"]="Trợ giảng",["CNV"]="CNV",
        ["SACH"]="Sách",["DO_AN"]="Đồ án",["LUAN_VAN"]="Luận văn",["KHAC"]="Khác",["CHUA_PHAN_LOAI"]="Chưa phân loại",["DU_KIEN"]="Dự kiến",["DA_XAC_NHAN"]="Đã xác nhận",
        ["SAN_SANG"]="Sẵn sàng",["DANG_XU_LY"]="Đang xử lý",["DANG_MUON"]="Đang mượn",["DA_TRA"]="Đã trả",["MAT"]="Mất",["HU_HONG"]="Hư hỏng",["THANH_LY"]="Đã thanh lý",["THAT_LAC"]="Thất lạc",["TOT"]="Tốt",["CU"]="Cũ",
        ["HOAT_DONG"]="Hoạt động",["NGUNG_HOAT_DONG"]="Ngừng hoạt động",["KHOP"]="Khớp",["CHUA_KIEM"]="Chưa kiểm",["SAI_VI_TRI"]="Sai vị trí",["THUA"]="Thừa ngoài danh sách",["THIEU"]="Thiếu sau kiểm kê",["DANG_KIEM"]="Đang kiểm",["HOAN_TAT"]="Hoàn tất",["HUY"]="Đã hủy",
        ["DE_NGHI"]="Chờ duyệt/chốt",["DA_THANH_LY"]="Đã thanh lý",["TU_CHOI"]="Đã từ chối",["CHUA_XU_LY"]="Chưa xử lý",["DA_XU_LY"]="Đã xử lý",["DA_HUY"]="Đã hủy hiệu lực",["QUA_HAN"]="Quá hạn",["MAT_SACH"]="Mất sách",["HONG_TRANG"]="Hỏng trang",["PHI_XU_LY"]="Phí kỹ thuật",
        ["DEN_TIEN"]="Đền tiền",["DEN_SACH"]="Đền sách thay thế",["TIEN_MAT"]="Tiền mặt",["CHUYEN_KHOAN"]="Chuyển khoản đã đối chiếu",["BINH_THUONG"]="Bình thường",["MOI"]="Mới",["GOP_Y"]="Góp ý",["DANH_GIA"]="Đánh giá tài liệu",["DE_XUAT"]="Đề xuất bổ sung sách",["THUC_HIEN"]="Sinh viên thực hiện",["HUONG_DAN"]="Hướng dẫn"
    };
    public static string Display(string value) => Codes.TryGetValue(value, out var text) ? text : value;
    public static readonly IReadOnlyDictionary<string,string> Columns = new Dictionary<string,string>
    {
        ["ReaderId"]="ID",["AccountId"]="ID tài khoản",["SchoolId"]="Mã trường",["Name"]="Họ tên",["ReaderType"]="Đối tượng",["Faculty"]="Khoa",["Major"]="Ngành",["ProfileStatus"]="Hồ sơ",["CanBorrow"]="Quyền mượn",["ActiveLoans"]="Đang mượn",["UnresolvedFines"]="Khoản chưa xử lý",["BorrowBlockedUntil"]="Hạn khóa",["BorrowBlockReason"]="Lý do khóa",
        ["Username"]="Tên đăng nhập",["Role"]="Vai trò",["IsActive"]="Đang hoạt động",["DisplayName"]="Họ tên",["ReaderName"]="Bạn đọc",["ReaderCode"]="Mã trường",["TitleName"]="Nhan đề",["Barcode"]="Số ĐKCB",["RegistrationNumber"]="Số ĐKCB",["DueDate"]="Hạn trả",["BorrowedAt"]="Ngày mượn",["ReturnedAt"]="Ngày trả / báo mất",["Status"]="Trạng thái",["Amount"]="Số tiền (đồng)",
        ["ViolationType"]="Loại vi phạm",["Description"]="Căn cứ",["CreatedAt"]="Thời điểm",["Action"]="Thao tác",["ActorName"]="Người thực hiện",["OccurredAt"]="Thời điểm",["TableName"]="Đối tượng",["RecordKey"]="Mã tham chiếu",["Subject"]="Tiêu đề",["Content"]="Nội dung",["FeedbackType"]="Loại phản hồi",["Rating"]="Điểm",["StaffReply"]="Nội dung xử lý",["LockerKey"]="Chìa khóa",["EnteredAt"]="Giờ vào",["ExitedAt"]="Giờ ra",
        ["MaDDC"]="Mã DDC",["TenMuc"]="Tên mục",["NguonThamKhao"]="Nguồn tham khảo",["DaDoiChieu"]="Đã đối chiếu",["ViTriTraBanIn"]="Vị trí tra bản in",["NhanDe"]="Nhan đề",["LoaiTaiLieu"]="Loại tài liệu",["TrangThaiPhanLoai"]="Phân loại",["KyHieuXepGia"]="Ký hiệu xếp giá",["NgayNhap"]="Ngày nhập",["GiaBia"]="Giá bìa",["MaVach"]="Số ĐKCB",["SoDangKyCaBiet"]="Số ĐKCB",["TrangThai"]="Trạng thái",["TinhTrang"]="Tình trạng",["KetQua"]="Kết quả",["DayKe"]="Dãy kệ",["Ngan"]="Ngăn",["IdKiemKe"]="Mã đợt",["TenKiemKe"]="Tên đợt kiểm kê",["ThoiDiemBatDau"]="Bắt đầu",["ThoiDiemKetThuc"]="Kết thúc",["SoDong"]="Tổng dòng",["DuKien"]="Dự kiến",["Thieu"]="Thiếu",["IdChiTietKiemKe"]="ID dòng",["IdBanTaiLieu"]="ID bản sách",["CoTrongDanhSach"]="Trong danh sách",["IdViTriDuKien"]="Vị trí dự kiến",["IdViTriThucTe"]="Vị trí thực tế",["IdNguoiKiemKe"]="Người kiểm",["ThoiDiemKiem"]="Thời điểm kiểm",["LyDoDeNghi"]="Lý do đề nghị",["CanCuQuyetDinh"]="Căn cứ quyết định",["NhanTruong"]="Trường",["ChiThi1"]="Chỉ thị 1",["ChiThi2"]="Chỉ thị 2",["MaTruongCon"]="Mã con",["NoiDung"]="Nội dung",["Nhom"]="Lần xuất hiện"
    };
}
