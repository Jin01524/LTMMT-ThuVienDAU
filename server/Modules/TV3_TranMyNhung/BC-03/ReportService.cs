using ThuVienDAU.Catalog;
using ThuVienDAU.Circulation.BC03;

namespace ThuVienDAU.Circulation;

public sealed partial class CirculationService
{
    private async Task<CirculationDashboardReport> Statistics(CatalogStore s, StatisticsQuery q, string name, string role, CancellationToken ct)
    {
        if (q.FromDate.Date > q.ToDate.Date || (q.ToDate.Date - q.FromDate.Date).TotalDays > 366 || q.ToDate.Year >= 9999) throw new ArgumentException("Khoảng thống kê phải hợp lệ và không quá 367 ngày.");
        var args = new (string, object?)[] { ("from", q.FromDate.Date), ("to", q.ToDate.Date.AddDays(1)), ("now", Now) };
        var totals = await s.Rows("""
            SELECT
            (SELECT COUNT(*) FROM PhieuMuon WHERE ThoiDiemMuon>=@from AND ThoiDiemMuon<@to AND TrangThai<>'HUY') TotalLoanTickets,
            (SELECT COUNT(*) FROM ChiTietPhieuMuon c JOIN PhieuMuon p USING(IdPhieuMuon) WHERE p.ThoiDiemMuon>=@from AND p.ThoiDiemMuon<@to AND c.TrangThai<>'HUY') TotalBorrowedCopies,
            (SELECT COUNT(*) FROM ChiTietPhieuMuon WHERE ThoiDiemTra>=@from AND ThoiDiemTra<@to AND TrangThai='DA_TRA') TotalReturnedCopies,
            (SELECT COUNT(*) FROM NhatKy WHERE HanhDong='GIA_HAN' AND ThoiDiem>=@from AND ThoiDiem<@to) TotalRenewals,
            (SELECT COUNT(*) FROM ChiTietPhieuMuon WHERE TrangThai='DANG_MUON' AND HanTra<@now) CurrentOverdueCopies,
            (SELECT COUNT(*) FROM ChiTietPhieuMuon WHERE TrangThai='DA_TRA' AND ThoiDiemTra>HanTra AND ThoiDiemTra>=@from AND ThoiDiemTra<@to) LateReturnedInPeriod,
            (SELECT COUNT(*) FROM LuotVaoPhongDoc WHERE ThoiDiemVao>=@from AND ThoiDiemVao<@to) ReadingRoomVisitsInPeriod,
            (SELECT COUNT(*) FROM LuotVaoPhongDoc WHERE ThoiDiemRa IS NULL) CurrentlyInReadingRoom,
            (SELECT COALESCE(SUM(SoTien),0) FROM ViPham WHERE ThoiDiemLap>=@from AND ThoiDiemLap<@to AND TrangThai<>'DA_HUY') TotalAssessedFinesInPeriod,
            (SELECT COALESCE(SUM(SoTienThu),0) FROM PhieuThu WHERE ThoiDiemThu>=@from AND ThoiDiemThu<@to) TotalCollectedReceiptsInPeriod,
            (SELECT COUNT(*) FROM PhieuThu WHERE ThoiDiemThu>=@from AND ThoiDiemThu<@to) ReceiptCountInPeriod,
            (SELECT COALESCE(SUM(SoTien),0) FROM ViPham WHERE TrangThai='CHUA_XU_LY') TotalOutstandingUnpaidFines,
            (SELECT COALESCE(SUM(SoTienThu),0) FROM PhieuThu WHERE ThoiDiemThu>=@from AND ThoiDiemThu<@to AND HinhThuc='TIEN_MAT') CashCollectedInPeriod,
            (SELECT COALESCE(SUM(SoTienThu),0) FROM PhieuThu WHERE ThoiDiemThu>=@from AND ThoiDiemThu<@to AND HinhThuc='CHUYEN_KHOAN') TransferCollectedInPeriod
            """, ct, args);
        var report = Map<CirculationDashboardReport>(totals.Single()); report.ViewerName = name; report.ViewerRole = role; report.FromDate = q.FromDate.Date; report.ToDate = q.ToDate.Date;
        report.DailyRows = Map<DailyCirculationRow>(await s.Rows("""
            SELECT ReportDate,SUM(BorrowedCount) BorrowedCount,SUM(ReturnedCount) ReturnedCount,SUM(ReadingRoomVisits) ReadingRoomVisits,SUM(FineAssessed) FineAssessed,SUM(FineCollected) FineCollected FROM (
              SELECT DATE(p.ThoiDiemMuon) ReportDate,COUNT(*) BorrowedCount,0 ReturnedCount,0 ReadingRoomVisits,0 FineAssessed,0 FineCollected FROM ChiTietPhieuMuon c JOIN PhieuMuon p USING(IdPhieuMuon) WHERE p.ThoiDiemMuon>=@from AND p.ThoiDiemMuon<@to AND c.TrangThai<>'HUY' GROUP BY DATE(p.ThoiDiemMuon)
              UNION ALL SELECT DATE(ThoiDiemTra),0,COUNT(*),0,0,0 FROM ChiTietPhieuMuon WHERE TrangThai='DA_TRA' AND ThoiDiemTra>=@from AND ThoiDiemTra<@to GROUP BY DATE(ThoiDiemTra)
              UNION ALL SELECT DATE(ThoiDiemVao),0,0,COUNT(*),0,0 FROM LuotVaoPhongDoc WHERE ThoiDiemVao>=@from AND ThoiDiemVao<@to GROUP BY DATE(ThoiDiemVao)
              UNION ALL SELECT DATE(ThoiDiemLap),0,0,0,SUM(SoTien),0 FROM ViPham WHERE TrangThai<>'DA_HUY' AND ThoiDiemLap>=@from AND ThoiDiemLap<@to GROUP BY DATE(ThoiDiemLap)
              UNION ALL SELECT DATE(ThoiDiemThu),0,0,0,0,SUM(SoTienThu) FROM PhieuThu WHERE ThoiDiemThu>=@from AND ThoiDiemThu<@to GROUP BY DATE(ThoiDiemThu)
            ) x GROUP BY ReportDate ORDER BY ReportDate
            """, ct, args));
        return report;
    }
    private static string LoanStatusLabel(string? status) => status switch
    {
        "DANG_MUON" => "Đang mượn",
        "DA_TRA" => "Đã trả",
        "MAT" => "Báo mất",
        "HUY" => "Đã hủy",
        _ => status ?? ""
    };

    private static string ViolationStatusLabel(string? status) => status switch
    {
        "CHUA_XU_LY" => "Chưa xử lý",
        "DA_XU_LY" => "Đã thu",
        "DA_HUY" => "Đã hủy hiệu lực",
        _ => status ?? ""
    };

    private static string PaymentMethodLabel(string? method) => method switch
    {
        "TIEN_MAT" => "Tiền mặt",
        "CHUYEN_KHOAN" => "Chuyển khoản",
        _ => method ?? ""
    };

    private async Task<ReceiptDocument> Receipt(CatalogStore s, ReceiptQuery q, CancellationToken ct)
    {
        if (q.Id <= 0) throw new ArgumentException("Mã phiếu không hợp lệ.");
        if (q.Kind == "LOAN")
        {
            var rows = await s.Rows("SELECT p.*,d.MaDinhDanhTruong,d.HoTen,d.LoaiDocGia,a.TenDangNhap FROM PhieuMuon p JOIN DocGia d USING(IdDocGia) JOIN TaiKhoan a ON a.IdTaiKhoan=p.IdThuThu WHERE p.IdPhieuMuon=@id", ct, ("id", q.Id));
            if (rows.Count != 1) throw new InvalidOperationException("Không tìm thấy phiếu mượn.");
            var row = rows[0];
            string purposeLabel = "Mượn thông thường", purposeNote = "";
            var auditRows = await s.Rows("SELECT JSON_UNQUOTE(ChiTiet->'$.after.borrowPurposeLabel') Label, JSON_UNQUOTE(ChiTiet->'$.after.purposeNote') Note FROM NhatKy WHERE BangDuLieu='PhieuMuon' AND KhoaBanGhi=@id AND HanhDong='MUON_SACH' ORDER BY IdNhatKy DESC LIMIT 1", ct, ("id", q.Id.ToString()));
            if (auditRows.Count == 1)
            {
                var lbl = auditRows[0]["Label"]?.ToString();
                if (!string.IsNullOrWhiteSpace(lbl) && lbl != "null") purposeLabel = lbl;
                var n = auditRows[0]["Note"]?.ToString();
                if (!string.IsNullOrWhiteSpace(n) && n != "null") purposeNote = n;
            }
            var lines = new List<string> { "THƯ VIỆN TRƯỜNG ĐẠI HỌC KIẾN TRÚC ĐÀ NẴNG", $"PHIẾU MƯỢN #{q.Id}", $"Độc giả: {row["HoTen"]} ({row["MaDinhDanhTruong"]})", $"Thủ thư: {row["TenDangNhap"]} | Ngày mượn: {row["ThoiDiemMuon"]:dd/MM/yyyy HH:mm}", $"Mục đích mượn: {purposeLabel}" };
            if (!string.IsNullOrWhiteSpace(purposeNote)) lines.Add($"Ghi chú học tập/nghiên cứu: {purposeNote}");
            lines.Add("");
            var copies = await s.Rows("SELECT c.IdDauTaiLieu,b.MaVach,b.SoDangKyCaBiet,c.HanTra,c.TrangThai FROM ChiTietPhieuMuon c JOIN BanTaiLieu b USING(IdBanTaiLieu) WHERE c.IdPhieuMuon=@id ORDER BY c.IdChiTietMuon", ct, ("id", q.Id));
            var slipRows = new List<string[]>();
            int index = 0;
            foreach (var copy in copies)
            {
                index++;
                var bib = await MarcService.Summary(s, Id(copy, "IdDauTaiLieu"), ct);
                var statusText = LoanStatusLabel(copy["TrangThai"]?.ToString());
                var regNo = copy["SoDangKyCaBiet"]?.ToString() ?? "";
                var titleCell = string.IsNullOrWhiteSpace(bib.TacGia) ? bib.NhanDe : $"{bib.NhanDe}\nTác giả: {bib.TacGia}";
                var codeCell = string.IsNullOrWhiteSpace(bib.ISBN) ? regNo : $"{regNo}\nISBN: {bib.ISBN}";
                slipRows.Add([index.ToString(), titleCell, codeCell, $"{copy["HanTra"]:dd/MM/yyyy}", statusText]);
                lines.Add($"{bib.NhanDe} | {bib.TacGia}");
                lines.Add($"ISBN: {bib.ISBN} | Số ĐKCB: {regNo}");
                lines.Add($"Hạn trả hiện tại: {copy["HanTra"]:dd/MM/yyyy} | {statusText}");
                lines.Add("");
            }
            var footerText = "Bạn đọc kiểm tra số lượng, tình trạng tài liệu và hạn trả trước khi rời quầy.";
            lines.Add(footerText);
            var meta = new List<ReceiptMetaItem>
            {
                new("Độc giả:", $"{row["HoTen"]} ({row["MaDinhDanhTruong"]})"),
                new("Ngày mượn:", $"{row["ThoiDiemMuon"]:dd/MM/yyyy HH:mm}"),
                new("Thủ thư:", $"{row["TenDangNhap"]}"),
                new("Mục đích mượn:", purposeLabel),
                new("Số tài liệu:", $"{copies.Count} bản")
            };
            if (!string.IsNullOrWhiteSpace(purposeNote))
                meta.Add(new("Ghi chú:", purposeNote));
            var slip = new ReceiptSlipData(
                "PHIẾU MƯỢN TÀI LIỆU",
                $"PM-{q.Id:D6}",
                meta.ToArray(),
                [
                    new("STT", 0.07f),
                    new("Nhan đề tài liệu / Tác giả", 0.43f),
                    new("Số ĐKCB / ISBN", 0.22f),
                    new("Hạn trả", 0.14f),
                    new("Trạng thái", 0.14f)
                ],
                slipRows.ToArray(),
                [footerText],
                "NGƯỜI MƯỢN",
                "THỦ THƯ LẬP PHIẾU");
            return new("Phiếu mượn", lines.ToArray(), slip);
        }
        if (q.Kind == "RECEIPT")
        {
            var rows = await s.Rows("SELECT p.*,d.HoTen,d.MaDinhDanhTruong,a.TenDangNhap FROM PhieuThu p JOIN DocGia d USING(IdDocGia) JOIN TaiKhoan a ON a.IdTaiKhoan=p.IdNguoiThu WHERE p.IdPhieuThu=@id", ct, ("id", q.Id));
            if (rows.Count != 1) throw new InvalidOperationException("Không tìm thấy biên lai."); var row = rows[0];
            var methodLabel = PaymentMethodLabel(row["HinhThuc"]?.ToString());
            var lines = new List<string> { "THƯ VIỆN TRƯỜNG ĐẠI HỌC KIẾN TRÚC ĐÀ NẴNG", $"BIÊN LAI THU TIỀN #{q.Id}", $"Độc giả: {row["HoTen"]} ({row["MaDinhDanhTruong"]})", $"Người thu: {row["TenDangNhap"]} | {row["ThoiDiemThu"]:dd/MM/yyyy HH:mm}", $"Hình thức: {methodLabel}", "" };
            var items = await s.Rows("SELECT IdViPham,CanCu,SoTien,TrangThai,LyDoHuy FROM ViPham WHERE IdPhieuThu=@id ORDER BY IdViPham", ct, ("id", q.Id));
            var slipRows = new List<string[]>();
            foreach (var item in items)
            {
                var st = ViolationStatusLabel(item["TrangThai"]?.ToString());
                var desc = item["CanCu"]?.ToString() ?? "";
                if (item["LyDoHuy"] is not null) desc += $"\nLý do hủy: {item["LyDoHuy"]}";
                slipRows.Add([$"#{item["IdViPham"]}", desc, st, $"{item["SoTien"]:N0} đ"]);
                lines.Add($"VP#{item["IdViPham"]}: {item["SoTien"]:N0}đ | {st} | {item["CanCu"]}" + (item["LyDoHuy"] is null ? "" : $" | Lý do hủy: {item["LyDoHuy"]}"));
            }
            lines.Add($"TỔNG THỰC THU: {row["SoTienThu"]:N0} đồng");
            var note = "Hủy hiệu lực vi phạm không xóa biên lai đã thu và không tự động hoàn tiền.";
            lines.Add(note);
            var slip = new ReceiptSlipData(
                "BIÊN LAI THU TIỀN",
                $"BL-{q.Id:D6}",
                [
                    new("Độc giả:", $"{row["HoTen"]} ({row["MaDinhDanhTruong"]})"),
                    new("Ngày thu:", $"{row["ThoiDiemThu"]:dd/MM/yyyy HH:mm}"),
                    new("Người thu:", $"{row["TenDangNhap"]}"),
                    new("Hình thức thu:", methodLabel),
                    new("Tổng thực thu:", $"{row["SoTienThu"]:N0} đồng")
                ],
                [
                    new("Mã VP", 0.12f),
                    new("Nội dung / Căn cứ xử lý", 0.52f),
                    new("Trạng thái", 0.16f),
                    new("Số tiền", 0.20f, AlignRight: true)
                ],
                slipRows.ToArray(),
                [$"TỔNG CỘNG THỰC THU: {row["SoTienThu"]:N0} đồng", note],
                "NGƯỜI NỘP TIỀN",
                "NGƯỜI THU TIỀN");
            return new("Biên lai thu tiền", lines.ToArray(), slip);
        }
        if (q.Kind == "NOTICE")
        {
            var rows = await s.Rows("SELECT v.*,d.HoTen,d.MaDinhDanhTruong,d.LoaiDocGia,k.TenKhoa FROM ViPham v JOIN DocGia d USING(IdDocGia) LEFT JOIN Khoa k USING(IdKhoa) WHERE v.IdViPham=@id AND v.LoaiViPham='QUA_HAN' AND v.SoTien=0 AND d.LoaiDocGia<>'SINH_VIEN'", ct, ("id", q.Id));
            if (rows.Count != 1) throw new InvalidOperationException("Không tìm thấy thông báo đơn vị."); var row = rows[0];
            var unit = row["TenKhoa"]?.ToString() ?? "Đơn vị quản lý (cần bổ sung trước khi gửi)";
            var basis = row["CanCu"]!.ToString()!;
            var lines = new[] { "THƯ VIỆN TRƯỜNG ĐẠI HỌC KIẾN TRÚC ĐÀ NẴNG", $"THÔNG BÁO VI PHẠM THỜI HẠN MƯỢN #{q.Id}", $"Kính gửi: {unit}", $"Bạn đọc: {row["HoTen"]} ({row["MaDinhDanhTruong"]})", basis, "Đề nghị đơn vị quản lý phối hợp xử lý theo nội quy; báo cáo lãnh đạo trong báo cáo định kỳ.", "Bản này được lập để in/chuyển tới đơn vị; hệ thống chưa gửi thông báo tự động." };
            var slip = new ReceiptSlipData(
                "THÔNG BÁO VI PHẠM THỜI HẠN MƯỢN",
                $"TB-{q.Id:D6}",
                [
                    new("Kính gửi:", unit),
                    new("Cán bộ / GV:", $"{row["HoTen"]} ({row["MaDinhDanhTruong"]})"),
                    new("Ngày lập:", $"{row["ThoiDiemLap"]:dd/MM/yyyy HH:mm}")
                ],
                [
                    new("Nội dung / Căn cứ", 1.0f)
                ],
                [[basis]],
                ["Đề nghị đơn vị quản lý phối hợp xử lý theo nội quy; báo cáo lãnh đạo trong báo cáo định kỳ.", "Bản này được lập để in/chuyển tới đơn vị."],
                "XÁC NHẬN ĐƠN VỊ",
                "ĐẠI DIỆN THƯ VIỆN");
            return new("Thông báo đơn vị", lines, slip);
        }
        if (q.Kind == "RESERVATION")
        {
            var found = (await LoadReservationsAsync(s, reservationId: q.Id, ct: ct)).SingleOrDefault()
                ?? throw new InvalidOperationException("Không tìm thấy phiếu đặt trước.");
            var statusDetail = found.Status == "CHO_SACH"
                ? $"{found.StatusLabel} (hàng đợi #{found.QueuePosition})"
                : found.StatusLabel;
            var lines = new List<string>
            {
                "THƯ VIỆN TRƯỜNG ĐẠI HỌC KIẾN TRÚC ĐÀ NẴNG",
                $"PHIẾU ĐẶT TRƯỚC TÀI LIỆU #{found.ReservationCode}",
                $"Độc giả: {found.ReaderName} ({found.ReaderCode})",
                $"Ngày đặt: {found.CreatedAt:dd/MM/yyyy HH:mm} | Trạng thái: {statusDetail}",
                $"Nhan đề: {found.TitleName}",
                $"Mục đích dự kiến: {found.BorrowPurposeLabel}",
                "Mang phiếu đặt trước này quay lại thư viện khi có sách trả để đối chiếu và lập phiếu mượn chính thức."
            };
            var meta = new List<ReceiptMetaItem>
            {
                new("Độc giả:", $"{found.ReaderName} ({found.ReaderCode})"),
                new("Ngày đặt:", $"{found.CreatedAt:dd/MM/yyyy HH:mm}"),
                new("Mục đích dự kiến:", found.BorrowPurposeLabel),
                new("Trạng thái:", statusDetail)
            };
            if (!string.IsNullOrWhiteSpace(found.AssignedRegistrationNumber))
                meta.Add(new("Bản được giữ:", found.AssignedRegistrationNumber));
            if (!string.IsNullOrWhiteSpace(found.PurposeNote))
                meta.Add(new("Ghi chú:", found.PurposeNote));
            var slip = new ReceiptSlipData(
                "PHIẾU ĐẶT TRƯỚC TÀI LIỆU",
                found.ReservationCode,
                meta.ToArray(),
                [
                    new("STT", 0.08f),
                    new("Nhan đề tài liệu đặt trước", 0.44f),
                    new("Mã đầu sách", 0.14f),
                    new("Thời hạn dự kiến", 0.18f),
                    new("Trạng thái", 0.16f)
                ],
                [[
                    "1",
                    found.TitleName,
                    $"#{found.TitleId}",
                    found.BorrowPurpose == "HOC_TAP_NGHIEN_CUU" && found.SemesterMonths > 0 ? $"{found.SemesterMonths} tháng" : "Thông thường",
                    statusDetail
                ]],
                ["Vui lòng mang mã phiếu đặt trước này quay lại thư viện khi sách được trả về để xác nhận mượn và bắt đầu tính thời hạn mượn."],
                "NGƯỜI ĐẶT TRƯỚC",
                "THỦ THƯ LẬP PHIẾU");
            return new("Phiếu đặt trước", lines.ToArray(), slip);
        }
        throw new ArgumentException("Loại phiếu không hợp lệ.");
    }
}
