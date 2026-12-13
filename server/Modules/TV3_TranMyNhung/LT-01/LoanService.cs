using ThuVienDAU.Catalog;
using ThuVienDAU.Circulation.LT01;
using ThuVienDAU.Circulation.LT02;
using ThuVienDAU.Circulation.LT03;
using ThuVienDAU.Circulation.LT04;

namespace ThuVienDAU.Circulation;

public sealed partial class CirculationService
{
    private async Task<BorrowReaderLookup> LookupReader(CatalogStore s, string code, CancellationToken ct)
    {
        Need(code, 50, "Mã trường");
        var rows = await s.Rows("""
            SELECT d.IdDocGia ReaderId,d.MaDinhDanhTruong ReaderCode,d.HoTen FullName,d.LoaiDocGia ReaderType,
            d.TrangThaiHoSo ProfileStatus,d.DuocMuon CanBorrow,d.LyDoKhoa LockReason,
            (SELECT COUNT(*) FROM ChiTietPhieuMuon c WHERE c.IdDocGia=d.IdDocGia AND c.TrangThai='DANG_MUON') ActiveBorrowCount,
            (SELECT COUNT(*) FROM ChiTietPhieuMuon c WHERE c.IdDocGia=d.IdDocGia AND c.TrangThai='DANG_MUON' AND c.HanTra<@now) OverdueCount,
            (SELECT COALESCE(SUM(v.SoTien),0) FROM ViPham v WHERE v.IdDocGia=d.IdDocGia AND v.TrangThai='CHUA_XU_LY') UnpaidFineTotal
            FROM DocGia d WHERE d.MaDinhDanhTruong=@code
            """, ct, ("code", code.Trim()), ("now", Now));
        if (rows.Count != 1) throw new InvalidOperationException("Không tìm thấy độc giả theo mã trường.");
        if (rows[0]["ProfileStatus"]?.ToString() == "HOAT_DONG" && !Convert.ToBoolean(rows[0]["CanBorrow"])
            && await AutoUnlockExpiredSuspensionAsync(s, Id(rows[0], "ReaderId"), ct))
        {
            rows[0]["CanBorrow"] = true;
            rows[0]["LockReason"] = "";
        }
        var result = Map<BorrowReaderLookup>(rows[0]);
        result.MaxBorrowLimit = result.ReaderType == "SINH_VIEN" ? Rules.StudentMaxBooks : Rules.StaffMaxBooks;
        result.LoanDays = result.ReaderType == "SINH_VIEN" ? Rules.StandardStudentDays : Rules.StandardStaffDays;
        result.ActiveTitleIds = (await s.Rows("SELECT IdDauTaiLieu FROM ChiTietPhieuMuon WHERE IdDocGia=@id AND TrangThai='DANG_MUON'", ct, ("id", result.ReaderId))).Select(x => Id(x, "IdDauTaiLieu")).ToList();
        var activeReservations = await LoadReservationsAsync(s, readerId: result.ReaderId, activeOnly: true, ct: ct);
        result.ActiveReservationCount = activeReservations.Count;
        result.ReservedTitleIds = activeReservations.Select(x => x.TitleId).Distinct().ToList();
        return result;
    }
    private async Task<BorrowCopyLookup> LookupCopy(CatalogStore s, string code, CancellationToken ct)
    {
        Need(code, 100, "Mã bản sách");
        var rows = await s.Rows("""
            SELECT b.IdBanTaiLieu CopyId,b.IdDauTaiLieu TitleId,b.MaVach Barcode,b.SoDangKyCaBiet RegistrationNumber,
            d.NhanDe TitleName,d.LoaiTaiLieu TitleType,b.TrangThai Status,b.TinhTrang `Condition`,CONCAT(COALESCE(v.DayKe,''),' / ',COALESCE(v.Ngan,'')) LocationText
            FROM BanTaiLieu b JOIN DauTaiLieu d USING(IdDauTaiLieu) LEFT JOIN ViTriLuuTru v USING(IdViTri)
            WHERE b.MaVach=@code OR b.SoDangKyCaBiet=@code LIMIT 1
            """, ct, ("code", code.Trim()));
        if (rows.Count != 1) throw new InvalidOperationException("Không tìm thấy bản sách.");
        var result = Map<BorrowCopyLookup>(rows[0]);
        var titleCopies = await s.Rows("SELECT IdBanTaiLieu, TrangThai, TinhTrang FROM BanTaiLieu WHERE IdDauTaiLieu=@tid", ct, ("tid", result.TitleId));
        var titleReservations = await LoadReservationsAsync(s, titleId: result.TitleId, activeOnly: true, ct: ct);
        var heldByCopy = titleReservations
            .Where(r => r.Status == "SAN_SANG_NHAN" && r.AssignedCopyId.HasValue)
            .ToDictionary(r => r.AssignedCopyId!.Value, r => r);
        result.AvailableCopyCount = titleCopies.Count(c =>
            c["TrangThai"]?.ToString() == "SAN_SANG"
            && c["TinhTrang"]?.ToString() != "HU_HONG"
            && !heldByCopy.ContainsKey(Id(c, "IdBanTaiLieu")));
        result.ActiveLoanCopyCount = titleCopies.Count(c => c["TrangThai"]?.ToString() == "DANG_MUON");
        if (heldByCopy.TryGetValue(result.CopyId, out var holder))
        {
            result.HeldForReaderId = holder.ReaderId;
            result.HeldForReaderCode = holder.ReaderCode;
            result.HeldForReaderName = holder.ReaderName;
        }
        return result;
    }
    private async Task<BorrowReceiptResult> Borrow(CatalogStore s, BorrowCommand q, int actor, CancellationToken ct)
    {
        Rules.RequireOpen(Now, true);
        int maxSelectable = Math.Max(Rules.StudentMaxBooks, Rules.StaffMaxBooks);
        if (q.CopyIds is null || q.CopyIds.Length < 1 || q.CopyIds.Length > maxSelectable || q.CopyIds.Distinct().Count() != q.CopyIds.Length || q.CopyIds.Any(x => x <= 0)) throw new ArgumentException($"Danh sách mượn phải gồm 1–{maxSelectable} bản sách khác nhau.");
        var reader = await Reader(s, q.ReaderId, ct);
        await CheckReader(s, reader, false, ct, fulfillingReservations: -1);
        bool student = reader["LoaiDocGia"]?.ToString() == "SINH_VIEN";
        var active = await s.Rows("SELECT IdDauTaiLieu FROM ChiTietPhieuMuon WHERE IdDocGia=@id AND TrangThai='DANG_MUON'", ct, ("id", q.ReaderId));
        if (active.Count + q.CopyIds.Length > (student ? Rules.StudentMaxBooks : Rules.StaffMaxBooks)) throw new InvalidOperationException("Số sách vượt hạn mức độc giả.");
        var purpose = string.IsNullOrWhiteSpace(q.Purpose) ? "THONG_THUONG" : q.Purpose.Trim().ToUpperInvariant();
        if (purpose is not ("THONG_THUONG" or "HOC_TAP_NGHIEN_CUU"))
            throw new ArgumentException("Mục đích mượn không hợp lệ.");
        var purposeNote = q.PurposeNote?.Trim() ?? "";
        if (purposeNote.Length > 300)
            throw new ArgumentException("Ghi chú mục đích mượn tối đa 300 ký tự.");

        var titleLookupRows = await s.Rows($"SELECT DISTINCT IdDauTaiLieu FROM BanTaiLieu WHERE IdBanTaiLieu IN ({string.Join(",", q.CopyIds)}) ORDER BY IdDauTaiLieu ASC", ct);
        foreach (var tr in titleLookupRows)
            await LockTitleCopiesAsync(s, Id(tr, "IdDauTaiLieu"), ct);

        var titles = active.Select(x => Id(x, "IdDauTaiLieu")).ToHashSet();
        var copies = new List<Dictionary<string, object?>>();
        var fulfilledReservations = new List<(StudyReservationItem Reservation, int CopyId)>();
        var activeReaderReservations = await LoadReservationsAsync(s, readerId: q.ReaderId, activeOnly: true, ct: ct);

        foreach (int id in q.CopyIds.Order())
        {
            var rows = await s.Rows("SELECT b.*,d.NhanDe,d.LoaiTaiLieu FROM BanTaiLieu b JOIN DauTaiLieu d USING(IdDauTaiLieu) WHERE b.IdBanTaiLieu=@id FOR UPDATE", ct, ("id", id));
            if (rows.Count != 1 || rows[0]["TrangThai"]?.ToString() != "SAN_SANG" || rows[0]["TinhTrang"]?.ToString() == "HU_HONG") throw new InvalidOperationException("Có sách không sẵn sàng để mượn.");
            EnsureBorrowableTitleType(rows[0]["LoaiTaiLieu"]?.ToString(), rows[0]["NhanDe"]?.ToString());
            var titleId = Id(rows[0], "IdDauTaiLieu");
            if (!titles.Add(titleId)) throw new InvalidOperationException("Không mượn hai bản cùng nhan đề.");

            var titleReservations = await LoadReservationsAsync(s, titleId: titleId, activeOnly: true, ct: ct);
            var heldOnThisCopy = titleReservations.FirstOrDefault(r => r.Status == "SAN_SANG_NHAN" && r.AssignedCopyId == id);
            if (heldOnThisCopy is not null)
            {
                if (heldOnThisCopy.ReaderId != q.ReaderId)
                    throw new InvalidOperationException($"Bản sách {rows[0]["SoDangKyCaBiet"]} đang được giữ cho độc giả đã đặt trước ({heldOnThisCopy.ReaderCode} - {heldOnThisCopy.ReaderName}).");
                fulfilledReservations.Add((heldOnThisCopy, id));
            }
            else
            {
                var unheldCopyCount = (await s.Rows("SELECT IdBanTaiLieu FROM BanTaiLieu WHERE IdDauTaiLieu=@tid AND TrangThai='SAN_SANG' AND TinhTrang<>'HU_HONG'", ct, ("tid", titleId)))
                    .Count(c => !titleReservations.Any(r => r.Status == "SAN_SANG_NHAN" && r.AssignedCopyId == Id(c, "IdBanTaiLieu")));
                var waitingForTitle = titleReservations.FirstOrDefault(r => r.Status == "CHO_SACH" && r.ReaderId == q.ReaderId);
                if (waitingForTitle is not null)
                {
                    fulfilledReservations.Add((waitingForTitle, id));
                }
                else if (unheldCopyCount <= 0)
                {
                    throw new InvalidOperationException($"Bản sách {rows[0]["SoDangKyCaBiet"]} đang được giữ cho bạn đọc đặt trước.");
                }
            }

            copies.Add(rows[0]);
        }

        int otherActiveReservations = activeReaderReservations.Count(r => fulfilledReservations.All(f => f.Reservation.ReservationId != r.ReservationId));
        if (active.Count + copies.Count + otherActiveReservations > (student ? Rules.StudentMaxBooks : Rules.StaffMaxBooks))
            throw new InvalidOperationException("Tổng số sách đang mượn, phiếu hiện tại và đặt trước đang giữ vượt hạn mức độc giả.");

        int? semesterMonths = null;
        string purposeLabel;
        DateTime now = Now;
        DateTime due;
        if (purpose == "HOC_TAP_NGHIEN_CUU")
        {
            int months = q.SemesterMonths ?? Rules.StudyDefaultMonths;
            if (months < Rules.StudyDefaultMonths || months > Rules.StudyMaxMonths)
                throw new ArgumentException($"Thời hạn mượn học tập/nghiên cứu phải trong khoảng {Rules.StudyDefaultMonths}–{Rules.StudyMaxMonths} tháng (1 học kỳ).");
            semesterMonths = months;
            purposeLabel = $"Học tập / nghiên cứu (1 học kỳ · {months} tháng)";
            due = CirculationRules.EndOfDay(now.AddMonths(months));
        }
        else
        {
            if (q.SemesterMonths is not null)
                throw new ArgumentException("Mượn thông thường không dùng thời hạn theo học kỳ.");
            purposeLabel = "Mượn thông thường";
            due = CirculationRules.EndOfDay(now.AddDays(student ? Rules.StandardStudentDays : Rules.StandardStaffDays));
        }
        int loanId = await s.Execute("INSERT INTO PhieuMuon(IdDocGia,IdThuThu,ThoiDiemMuon) VALUES(@reader,@actor,@now)", ct, ("reader", q.ReaderId), ("actor", actor), ("now", now));
        var result = new BorrowReceiptResult
        {
            LoanId = loanId,
            ReaderId = q.ReaderId,
            ReaderCode = reader["MaDinhDanhTruong"]!.ToString(),
            ReaderName = reader["HoTen"]!.ToString(),
            BorrowedAt = now,
            BorrowPurpose = purpose,
            BorrowPurposeLabel = purposeLabel,
            SemesterMonths = semesterMonths,
            PurposeNote = purposeNote,
            Items = new()
        };
        foreach (var copy in copies)
        {
            int copyId = Id(copy, "IdBanTaiLieu");
            int detailId = await s.Execute("INSERT INTO ChiTietPhieuMuon(IdPhieuMuon,IdDocGia,IdBanTaiLieu,IdDauTaiLieu,HanTra) VALUES(@loan,@reader,@copy,@title,@due)", ct, ("loan", loanId), ("reader", q.ReaderId), ("copy", copyId), ("title", Id(copy, "IdDauTaiLieu")), ("due", due));
            await s.Execute("UPDATE BanTaiLieu SET TrangThai='DANG_MUON' WHERE IdBanTaiLieu=@id", ct, ("id", copyId));
            result.Items.Add(new() { DetailId = detailId, Barcode = copy["MaVach"]!.ToString(), RegistrationNumber = copy["SoDangKyCaBiet"]!.ToString(), TitleName = copy["NhanDe"]!.ToString(), DueDate = due });
        }
        foreach (var (res, copyId) in fulfilledReservations)
        {
            await s.Audit(
                actor,
                "DAT_TRUOC_CAP_NHAT",
                "NhatKy",
                res.ReservationId.ToString(),
                new { status = res.Status, assignedCopyId = res.AssignedCopyId },
                new
                {
                    status = "DA_MUON",
                    titleId = res.TitleId,
                    readerId = res.ReaderId,
                    assignedCopyId = copyId,
                    loanId,
                    readyAt = res.ReadyAt,
                    note = $"Đã lập phiếu mượn #{loanId}",
                    updatedAt = now
                },
                ct);
        }
        await s.Audit(actor, "MUON_SACH", "PhieuMuon", loanId.ToString(), null, result, ct);
        return result;
    }
    private async Task<ActiveLoanCopyInfo> ReturnLookup(CatalogStore s, string code, CancellationToken ct)
    {
        Need(code, 100, "Mã bản sách");
        var rows = await s.Rows("""
            SELECT c.IdChiTietMuon DetailId,c.IdPhieuMuon LoanId,c.IdBanTaiLieu CopyId,c.IdDocGia ReaderId,
            d.MaDinhDanhTruong ReaderCode,d.HoTen ReaderName,b.MaVach Barcode,b.SoDangKyCaBiet RegistrationNumber,
            t.NhanDe TitleName,p.ThoiDiemMuon BorrowedAt,c.HanTra DueDate,b.TinhTrang CurrentCondition
            FROM ChiTietPhieuMuon c JOIN PhieuMuon p USING(IdPhieuMuon) JOIN DocGia d ON d.IdDocGia=c.IdDocGia
            JOIN BanTaiLieu b ON b.IdBanTaiLieu=c.IdBanTaiLieu JOIN DauTaiLieu t ON t.IdDauTaiLieu=c.IdDauTaiLieu
            WHERE c.TrangThai='DANG_MUON' AND (b.MaVach=@code OR b.SoDangKyCaBiet=@code) LIMIT 1
            """, ct, ("code", code.Trim()));
        if (rows.Count != 1) throw new InvalidOperationException("Không tìm thấy khoản đang mượn của bản sách.");
        var item = Map<ActiveLoanCopyInfo>(rows[0]); item.OverdueDays = Rules.Overdue(item.DueDate, Now).Raw; return item;
    }
    private async Task<List<ReturnProcessedItem>> Return(CatalogStore s, ReturnCommand q, int actor, CancellationToken ct)
    {
        if (q.Items is null || q.Items.Count is < 1 or > 50 || q.Items.Select(x => x.DetailId).Distinct().Count() != q.Items.Count) throw new ArgumentException("Danh sách trả phải có 1–50 khoản khác nhau.");
        var readers = new HashSet<int>();
        foreach (var input in q.Items) readers.Add(await DetailReader(s, input.DetailId, ct));
        foreach (int id in readers.Order()) await Reader(s, id, ct);
        var returnTitleRows = await s.Rows($"SELECT DISTINCT IdDauTaiLieu FROM ChiTietPhieuMuon WHERE IdChiTietMuon IN ({string.Join(",", q.Items.Select(x => x.DetailId))}) ORDER BY IdDauTaiLieu ASC", ct);
        foreach (var tr in returnTitleRows) await LockTitleCopiesAsync(s, Id(tr, "IdDauTaiLieu"), ct);
        var result = new List<ReturnProcessedItem>(); var loanIds = new HashSet<int>();
        foreach (var input in q.Items.OrderBy(x => x.DetailId))
        {
            if (input.ReturnOutcome is not ("BINH_THUONG" or "HU_HONG" or "MAT") || input.Note?.Length > 500) throw new ArgumentException("Kết quả trả/ghi chú không hợp lệ.");
            var detail = await Detail(s, input.DetailId, ct);
            if (detail["TrangThai"]?.ToString() != "DANG_MUON") throw new InvalidOperationException("Khoản mượn đã được xử lý trả/mất; tải lại danh sách.");
            int titleId = Id(detail, "IdDauTaiLieu");
            var copies = await s.Rows("SELECT * FROM BanTaiLieu WHERE IdBanTaiLieu=@id FOR UPDATE", ct, ("id", Id(detail, "IdBanTaiLieu")));
            var copy = copies.Single(); var info = await ReturnLookup(s, copy["MaVach"]!.ToString()!, ct);
            string copyStatus = input.ReturnOutcome == "BINH_THUONG" ? "SAN_SANG" : input.ReturnOutcome;
            string condition = input.ReturnOutcome == "HU_HONG" ? "HU_HONG" : copy["TinhTrang"]!.ToString()!;
            DateTime now = Now;
            await s.Execute("UPDATE ChiTietPhieuMuon SET TrangThai=@status,ThoiDiemTra=@now,IdNguoiNhanTra=@actor WHERE IdChiTietMuon=@id", ct, ("status", input.ReturnOutcome == "MAT" ? "MAT" : "DA_TRA"), ("now", now), ("actor", actor), ("id", input.DetailId));
            await s.Execute("UPDATE BanTaiLieu SET TrangThai=@status,TinhTrang=@condition WHERE IdBanTaiLieu=@id", ct, ("status", copyStatus), ("condition", condition), ("id", info.CopyId));
            await s.Audit(actor, "TRA_SACH", "ChiTietPhieuMuon", input.DetailId.ToString(), new { Status = "DANG_MUON" }, new { Condition = condition, Outcome = input.ReturnOutcome, input.Note, ReturnedAt = now }, ct);
            StudyReservationItem? promotedReservation = null;
            if (copyStatus == "SAN_SANG" && condition != "HU_HONG")
                promotedReservation = await PromoteNextWaitingReservationAsync(s, titleId, info.CopyId, actor, now, ct);
            loanIds.Add(info.LoanId);
            result.Add(new()
            {
                DetailId = input.DetailId,
                LoanId = info.LoanId,
                Barcode = info.Barcode,
                RegistrationNumber = info.RegistrationNumber,
                TitleName = info.TitleName,
                ReaderCode = info.ReaderCode,
                ReaderName = info.ReaderName,
                ReturnedAt = now,
                OverdueDays = info.OverdueDays,
                ReturnOutcome = input.ReturnOutcome,
                HasViolationBasis = info.OverdueDays > 0 || input.ReturnOutcome != "BINH_THUONG",
                ViolationSummary = $"{input.ReturnOutcome}; quá hạn thô {info.OverdueDays} ngày; cần đối chiếu lịch lễ/Tết tại mục Xử lý vi phạm.",
                ReservedForReaderId = promotedReservation?.ReaderId,
                ReservedForReaderCode = promotedReservation?.ReaderCode ?? "",
                ReservedForReaderName = promotedReservation?.ReaderName ?? "",
                ReservedNotice = promotedReservation is null
                    ? ""
                    : $"Giữ lại cho đặt trước của {promotedReservation.ReaderName} ({promotedReservation.ReaderCode})."
            });
        }
        foreach (int id in loanIds) await s.Execute("UPDATE PhieuMuon SET TrangThai='DA_DONG' WHERE IdPhieuMuon=@id AND NOT EXISTS(SELECT 1 FROM ChiTietPhieuMuon WHERE IdPhieuMuon=@id AND TrangThai='DANG_MUON')", ct, ("id", id));
        return result;
    }
    private async Task<List<RenewableLoanItem>> RenewList(CatalogStore s, string keyword, CancellationToken ct)
    {
        var rows = await s.Rows("""
            SELECT c.IdChiTietMuon DetailId,c.IdPhieuMuon LoanId,c.IdDocGia ReaderId,c.IdDauTaiLieu TitleId,
            d.MaDinhDanhTruong ReaderCode,d.HoTen ReaderName,d.LoaiDocGia ReaderType,b.MaVach Barcode,b.SoDangKyCaBiet RegistrationNumber,t.NhanDe TitleName,
            c.HanTra DueDate,c.SoLanGiaHan RenewCount,
            COALESCE((SELECT JSON_UNQUOTE(n.ChiTiet->'$.after.borrowPurpose') FROM NhatKy n WHERE n.BangDuLieu='PhieuMuon' AND n.KhoaBanGhi=CAST(c.IdPhieuMuon AS CHAR) AND n.HanhDong='MUON_SACH' ORDER BY n.IdNhatKy DESC LIMIT 1),'THONG_THUONG') BorrowPurpose,
            COALESCE((SELECT JSON_UNQUOTE(n.ChiTiet->'$.after.borrowPurposeLabel') FROM NhatKy n WHERE n.BangDuLieu='PhieuMuon' AND n.KhoaBanGhi=CAST(c.IdPhieuMuon AS CHAR) AND n.HanhDong='MUON_SACH' ORDER BY n.IdNhatKy DESC LIMIT 1),'Mượn thông thường') BorrowPurposeLabel
            FROM ChiTietPhieuMuon c JOIN DocGia d ON d.IdDocGia=c.IdDocGia
            JOIN BanTaiLieu b ON b.IdBanTaiLieu=c.IdBanTaiLieu JOIN DauTaiLieu t ON t.IdDauTaiLieu=c.IdDauTaiLieu
            WHERE c.TrangThai='DANG_MUON' AND (d.MaDinhDanhTruong LIKE @term ESCAPE '!' OR b.SoDangKyCaBiet LIKE @term ESCAPE '!' OR b.MaVach LIKE @term ESCAPE '!') ORDER BY c.IdChiTietMuon ASC LIMIT 1000
            """, ct, ("term", Term(keyword)));
        var items = Map<RenewableLoanItem>(rows);
        var waitingReservations = (await LoadReservationsAsync(s, activeOnly: true, ct: ct))
            .Where(r => r.Status == "CHO_SACH")
            .GroupBy(r => r.TitleId)
            .ToDictionary(g => g.Key, g => g.Count());
        var rule = Rules;
        foreach (var item in items)
        {
            item.MaxNewDueDate = item.BorrowPurpose == "HOC_TAP_NGHIEN_CUU"
                ? CirculationRules.EndOfDay(item.DueDate.AddMonths(rule.RenewMaxStudyMonths))
                : CirculationRules.EndOfDay(item.DueDate.AddDays(rule.RenewMaxNormalDays));
            int waitingCount = waitingReservations.GetValueOrDefault(item.TitleId);
            if (waitingCount > 0)
            {
                item.HasReservation = true;
                item.ReservationSummary = $"Đang có {waitingCount} lượt đặt trước";
                item.CanRenew = false;
                item.BlockReason = $"Tài liệu đang có {waitingCount} lượt đặt trước; bị chặn gia hạn tiếp.";
                continue;
            }
            try { await CheckReader(s, await Reader(s, item.ReaderId, ct), true, ct); item.CanRenew = true; item.BlockReason = item.BorrowPurpose == "HOC_TAP_NGHIEN_CUU" ? $"Không giới hạn số lần · Tối đa +{rule.RenewMaxStudyMonths} tháng/lần." : $"Không giới hạn số lần · Tối đa +{rule.RenewMaxNormalDays} ngày/lần."; }
            catch (InvalidOperationException ex) { item.CanRenew = false; item.BlockReason = ex.Message; }
        }
        return items;
    }
    private async Task<RenewResult> Renew(CatalogStore s, RenewCommand q, int actor, CancellationToken ct)
    {
        var rule = Rules;
        rule.RequireOpen(Now, false);
        if (rule.RequireNoOtherRequest && !q.ConfirmedNoOtherRequest) throw new ArgumentException("Thủ thư phải xác nhận không có bạn đọc khác đăng ký mượn tài liệu.");
        Need(q.Reason, 300, "Căn cứ gia hạn");
        int readerId = await DetailReader(s, q.DetailId, ct); var reader = await Reader(s, readerId, ct); await CheckReader(s, reader, true, ct);
        var detail = await Detail(s, q.DetailId, ct);
        if (detail["TrangThai"]?.ToString() != "DANG_MUON") throw new InvalidOperationException("Chỉ gia hạn khoản đang mượn.");
        int titleId = Id(detail, "IdDauTaiLieu");
        await LockTitleCopiesAsync(s, titleId, ct);
        int waitingReservations = (await LoadReservationsAsync(s, titleId: titleId, activeOnly: true, ct: ct))
            .Count(r => r.Status == "CHO_SACH");
        if (waitingReservations > 0)
            throw new InvalidOperationException("Tài liệu đang có bạn đọc đặt trước; không thể gia hạn tiếp.");
        DateTime old = Convert.ToDateTime(detail["HanTra"]), next = CirculationRules.EndOfDay(q.NewDueDate);
        if (next <= old || next <= Now) throw new ArgumentException("Hạn mới phải lớn hơn hạn hiện tại và thời điểm hiện tại.");
        var loanId = Id(detail, "IdPhieuMuon");
        var purposeRows = await s.Rows("SELECT JSON_UNQUOTE(ChiTiet->'$.after.borrowPurpose') P FROM NhatKy WHERE BangDuLieu='PhieuMuon' AND KhoaBanGhi=@id AND HanhDong='MUON_SACH' ORDER BY IdNhatKy DESC LIMIT 1", ct, ("id", loanId.ToString()));
        var purpose = purposeRows.Count == 1 ? (purposeRows[0]["P"]?.ToString() ?? "THONG_THUONG") : "THONG_THUONG";
        DateTime maxNext = purpose == "HOC_TAP_NGHIEN_CUU"
            ? CirculationRules.EndOfDay(old.AddMonths(rule.RenewMaxStudyMonths))
            : CirculationRules.EndOfDay(old.AddDays(rule.RenewMaxNormalDays));
        if (next > maxNext)
            throw new ArgumentException(purpose == "HOC_TAP_NGHIEN_CUU"
                ? $"Mượn học tập / nghiên cứu chỉ được gia hạn tối đa {rule.RenewMaxStudyMonths} tháng mỗi lần (đến hết {maxNext:dd/MM/yyyy})."
                : $"Mượn thông thường chỉ được gia hạn tối đa {rule.RenewMaxNormalDays} ngày mỗi lần (đến hết {maxNext:dd/MM/yyyy}).");
        if (Id(detail, "SoLanGiaHan") >= short.MaxValue) throw new InvalidOperationException("Số lần gia hạn vượt giới hạn lưu trữ.");
        await s.Execute("UPDATE ChiTietPhieuMuon SET HanTra=@next,SoLanGiaHan=SoLanGiaHan+1 WHERE IdChiTietMuon=@id", ct, ("next", next), ("id", q.DetailId));
        await s.Audit(actor, "GIA_HAN", "ChiTietPhieuMuon", q.DetailId.ToString(), new { DueDate = old }, new { DueDate = next, q.Reason, q.ConfirmedNoOtherRequest }, ct);
        var copy = (await s.Rows("SELECT b.MaVach,b.SoDangKyCaBiet,t.NhanDe FROM BanTaiLieu b JOIN DauTaiLieu t USING(IdDauTaiLieu) WHERE b.IdBanTaiLieu=@id", ct, ("id", Id(detail, "IdBanTaiLieu")))).Single();
        return new() { DetailId = q.DetailId, Barcode = copy["MaVach"]!.ToString(), RegistrationNumber = copy["SoDangKyCaBiet"]!.ToString(), TitleName = copy["NhanDe"]!.ToString(), Channel = "TAI_QUAY", NewRenewCount = Id(detail, "SoLanGiaHan") + 1, OldDueDate = old, NewDueDate = next };
    }
    private async Task<List<LoanHistoryRecord>> History(CatalogStore s, LoanHistoryFilter q, CancellationToken ct)
    {
        if (q.StatusFilter is not (null or "TAT_CA" or "DANG_MUON" or "QUA_HAN" or "DA_TRA" or "HU_HONG" or "MAT")) throw new ArgumentException("Trạng thái tra cứu không hợp lệ.");
        if (q.UseDateRange && (q.FromDate > q.ToDate || q.ToDate.Year >= 9999)) throw new ArgumentException("Khoảng ngày không hợp lệ.");
        var rows = await s.Rows("""
            SELECT c.IdChiTietMuon DetailId,c.IdPhieuMuon LoanId,p.TrangThai LoanStatus,d.MaDinhDanhTruong ReaderCode,d.HoTen ReaderName,d.LoaiDocGia ReaderType,
            b.MaVach Barcode,b.SoDangKyCaBiet RegistrationNumber,t.NhanDe TitleName,p.ThoiDiemMuon BorrowedAt,c.HanTra DueDate,c.ThoiDiemTra ReturnedAt,c.SoLanGiaHan RenewCount,c.TrangThai DetailStatus,
            COALESCE((SELECT JSON_UNQUOTE(n.ChiTiet->'$.after.condition') FROM NhatKy n WHERE n.BangDuLieu='ChiTietPhieuMuon' AND n.KhoaBanGhi=CAST(c.IdChiTietMuon AS CHAR) AND n.HanhDong='TRA_SACH' ORDER BY n.IdNhatKy DESC LIMIT 1),'') ReturnCondition,
            COALESCE((SELECT JSON_UNQUOTE(n.ChiTiet->'$.after.note') FROM NhatKy n WHERE n.BangDuLieu='ChiTietPhieuMuon' AND n.KhoaBanGhi=CAST(c.IdChiTietMuon AS CHAR) AND n.HanhDong='TRA_SACH' ORDER BY n.IdNhatKy DESC LIMIT 1),'') Note,
            COALESCE((SELECT JSON_UNQUOTE(n.ChiTiet->'$.after.borrowPurpose') FROM NhatKy n WHERE n.BangDuLieu='PhieuMuon' AND n.KhoaBanGhi=CAST(c.IdPhieuMuon AS CHAR) AND n.HanhDong='MUON_SACH' ORDER BY n.IdNhatKy DESC LIMIT 1),'THONG_THUONG') BorrowPurpose,
            COALESCE((SELECT JSON_UNQUOTE(n.ChiTiet->'$.after.borrowPurposeLabel') FROM NhatKy n WHERE n.BangDuLieu='PhieuMuon' AND n.KhoaBanGhi=CAST(c.IdPhieuMuon AS CHAR) AND n.HanhDong='MUON_SACH' ORDER BY n.IdNhatKy DESC LIMIT 1),'Mượn thông thường') BorrowPurposeLabel,
            COALESCE((SELECT JSON_UNQUOTE(n.ChiTiet->'$.after.purposeNote') FROM NhatKy n WHERE n.BangDuLieu='PhieuMuon' AND n.KhoaBanGhi=CAST(c.IdPhieuMuon AS CHAR) AND n.HanhDong='MUON_SACH' ORDER BY n.IdNhatKy DESC LIMIT 1),'') PurposeNote
            FROM ChiTietPhieuMuon c JOIN PhieuMuon p USING(IdPhieuMuon) JOIN DocGia d ON d.IdDocGia=c.IdDocGia JOIN BanTaiLieu b ON b.IdBanTaiLieu=c.IdBanTaiLieu JOIN DauTaiLieu t ON t.IdDauTaiLieu=c.IdDauTaiLieu
            WHERE (d.MaDinhDanhTruong LIKE @term ESCAPE '!' OR d.HoTen LIKE @term ESCAPE '!' OR b.SoDangKyCaBiet LIKE @term ESCAPE '!' OR b.MaVach LIKE @term ESCAPE '!' OR CAST(p.IdPhieuMuon AS CHAR) LIKE @term ESCAPE '!')
            AND (@range=0 OR (p.ThoiDiemMuon>=@from AND p.ThoiDiemMuon<@to)) ORDER BY c.IdChiTietMuon ASC LIMIT 1000
            """, ct, ("term", Term(q.Keyword)), ("range", q.UseDateRange), ("from", q.FromDate.Date), ("to", q.UseDateRange ? q.ToDate.Date.AddDays(1) : DateTime.MaxValue));
        var items = Map<LoanHistoryRecord>(rows);
        foreach (var item in items) { item.IsOverdue = item.DetailStatus == "DANG_MUON" && item.DueDate < Now; item.OverdueDays = Rules.Overdue(item.DueDate, item.ReturnedAt ?? Now).Raw; }
        return items.Where(x => string.IsNullOrEmpty(q.StatusFilter) || q.StatusFilter == "TAT_CA" || q.StatusFilter == "QUA_HAN" && x.IsOverdue || q.StatusFilter == "HU_HONG" && x.ReturnCondition == "HU_HONG" || q.StatusFilter != "QUA_HAN" && q.StatusFilter != "HU_HONG" && x.DetailStatus == q.StatusFilter).ToList();
    }
}
