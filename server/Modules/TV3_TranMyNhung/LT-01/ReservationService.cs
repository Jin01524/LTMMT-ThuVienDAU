using System.Text.Json;
using ThuVienDAU.Catalog;
using ThuVienDAU.Circulation.LT01;

namespace ThuVienDAU.Circulation;

public sealed partial class CirculationService
{
    internal sealed class ReservationRowState
    {
        public StudyReservationItem Item { get; init; } = new();
    }

    internal static readonly TimeSpan PickupHoldWindow = TimeSpan.FromDays(2);

    private static async Task ExpireOverdueReadyReservationsAsync(
        CatalogStore s,
        int actor,
        DateTime now,
        CancellationToken ct)
    {
        var active = await LoadReservationsAsync(s, activeOnly: true, ct: ct);
        var expiredTitleIds = active
            .Where(r => r.Status == "SAN_SANG_NHAN" && r.ReadyAt.HasValue && now > r.ReadyAt.Value.Add(PickupHoldWindow))
            .Select(r => r.TitleId)
            .Distinct()
            .OrderBy(id => id)
            .ToList();
        if (expiredTitleIds.Count == 0) return;

        foreach (var titleId in expiredTitleIds)
        {
            var copies = await LockTitleCopiesAsync(s, titleId, ct);
            var titleReservations = await LoadReservationsAsync(s, titleId: titleId, activeOnly: true, ct: ct);
            var expired = titleReservations
                .Where(r => r.Status == "SAN_SANG_NHAN" && r.ReadyAt.HasValue && now > r.ReadyAt.Value.Add(PickupHoldWindow))
                .OrderBy(r => r.ReservationId)
                .ToList();
            foreach (var r in expired)
            {
                var deadline = r.ReadyAt!.Value.Add(PickupHoldWindow);
                await s.Audit(
                    actor,
                    "DAT_TRUOC_CAP_NHAT",
                    "NhatKy",
                    r.ReservationId.ToString(),
                    new { status = r.Status, assignedCopyId = r.AssignedCopyId },
                    new
                    {
                        status = "DA_HUY",
                        titleId,
                        readerId = r.ReaderId,
                        assignedCopyId = (int?)null,
                        loanId = (int?)null,
                        note = $"Tự động hủy do quá 2 ngày không đến nhận sách (hạn nhận {deadline:dd/MM/yyyy HH:mm}).",
                        updatedAt = now
                    },
                    ct);

                if (r.AssignedCopyId is int copyId)
                {
                    var copyRow = copies.FirstOrDefault(c => Id(c, "IdBanTaiLieu") == copyId);
                    if (copyRow is not null && copyRow["TrangThai"]?.ToString() == "SAN_SANG" && copyRow["TinhTrang"]?.ToString() != "HU_HONG")
                        await PromoteNextWaitingReservationAsync(s, titleId, copyId, actor, now, ct);
                }
            }
        }
    }

    private static string ReservationStatusLabel(string status) => status switch
    {
        "CHO_SACH" => "Đang chờ sách trả",
        "SAN_SANG_NHAN" => "Sách đã trả · Chờ lập phiếu mượn",
        "DA_MUON" => "Đã mượn thành công",
        "DA_HUY" => "Đã hủy",
        _ => status
    };

    private static void EnsureBorrowableTitleType(string? titleType, string? titleName, bool isReservation = false)
    {
        if (string.Equals(titleType, "DO_AN", StringComparison.OrdinalIgnoreCase))
        {
            var label = string.IsNullOrWhiteSpace(titleName) ? "" : $" '{titleName}'";
            throw new InvalidOperationException(isReservation
                ? $"Tài liệu đồ án{label} chỉ đọc tại phòng đọc, không cho phép đặt trước mượn mang về."
                : $"Tài liệu đồ án{label} chỉ đọc tại phòng đọc, không cho phép mượn mang về.");
        }
    }

    private static async Task<List<Dictionary<string, object?>>> LockTitleCopiesAsync(CatalogStore s, int titleId, CancellationToken ct)
    {
        var titles = await s.Rows("SELECT IdDauTaiLieu, NhanDe FROM DauTaiLieu WHERE IdDauTaiLieu=@id FOR UPDATE", ct, ("id", titleId));
        if (titles.Count != 1) throw new KeyNotFoundException("Không tìm thấy đầu tài liệu.");
        return await s.Rows("SELECT IdBanTaiLieu, TrangThai, TinhTrang, MaVach, SoDangKyCaBiet FROM BanTaiLieu WHERE IdDauTaiLieu=@id ORDER BY IdBanTaiLieu ASC FOR UPDATE", ct, ("id", titleId));
    }

    private static async Task<List<StudyReservationItem>> LoadReservationsAsync(
        CatalogStore s,
        int? titleId = null,
        int? readerId = null,
        long? reservationId = null,
        bool activeOnly = false,
        string? keyword = null,
        CancellationToken ct = default)
    {
        var rows = await s.Rows("""
            SELECT c.IdNhatKy ReservationId,
                   CAST(JSON_UNQUOTE(c.ChiTiet->'$.after.readerId') AS UNSIGNED) ReaderId,
                   d.MaDinhDanhTruong ReaderCode,
                   d.HoTen ReaderName,
                   CAST(c.KhoaBanGhi AS UNSIGNED) TitleId,
                   t.NhanDe TitleName,
                   COALESCE(NULLIF(JSON_UNQUOTE(c.ChiTiet->'$.after.borrowPurpose'), 'null'),
                            CASE WHEN JSON_UNQUOTE(c.ChiTiet->'$.after.semesterMonths') IS NOT NULL AND JSON_UNQUOTE(c.ChiTiet->'$.after.semesterMonths')<>'null' THEN 'HOC_TAP_NGHIEN_CUU' ELSE 'THONG_THUONG' END) BorrowPurpose,
                   COALESCE(NULLIF(JSON_UNQUOTE(c.ChiTiet->'$.after.borrowPurposeLabel'), 'null'), '') BorrowPurposeLabel,
                   COALESCE(CAST(NULLIF(JSON_UNQUOTE(c.ChiTiet->'$.after.semesterMonths'), 'null') AS SIGNED), 0) SemesterMonths,
                   COALESCE(NULLIF(JSON_UNQUOTE(c.ChiTiet->'$.after.purposeNote'), 'null'), '') PurposeNote,
                   c.ThoiDiem CreatedAt,
                   COALESCE(
                       (SELECT JSON_UNQUOTE(u.ChiTiet->'$.after.status')
                        FROM NhatKy u
                        WHERE u.HanhDong='DAT_TRUOC_CAP_NHAT' AND u.BangDuLieu='NhatKy' AND u.KhoaBanGhi=CAST(c.IdNhatKy AS CHAR)
                        ORDER BY u.IdNhatKy DESC LIMIT 1),
                       'CHO_SACH') Status,
                   (SELECT CAST(NULLIF(JSON_UNQUOTE(u.ChiTiet->'$.after.assignedCopyId'), 'null') AS UNSIGNED)
                    FROM NhatKy u
                    WHERE u.HanhDong='DAT_TRUOC_CAP_NHAT' AND u.BangDuLieu='NhatKy' AND u.KhoaBanGhi=CAST(c.IdNhatKy AS CHAR)
                    ORDER BY u.IdNhatKy DESC LIMIT 1) AssignedCopyId,
                   (SELECT NULLIF(JSON_UNQUOTE(u.ChiTiet->'$.after.readyAt'), 'null')
                    FROM NhatKy u
                    WHERE u.HanhDong='DAT_TRUOC_CAP_NHAT' AND u.BangDuLieu='NhatKy' AND u.KhoaBanGhi=CAST(c.IdNhatKy AS CHAR)
                    ORDER BY u.IdNhatKy DESC LIMIT 1) ReadyAtRaw
            FROM NhatKy c
            JOIN DocGia d ON d.IdDocGia = CAST(JSON_UNQUOTE(c.ChiTiet->'$.after.readerId') AS UNSIGNED)
            JOIN DauTaiLieu t ON t.IdDauTaiLieu = CAST(c.KhoaBanGhi AS UNSIGNED)
            WHERE c.HanhDong='DAT_TRUOC_NGHIEN_CUU' AND c.BangDuLieu='DauTaiLieu'
              AND (@tid IS NULL OR CAST(c.KhoaBanGhi AS UNSIGNED)=@tid)
            ORDER BY c.IdNhatKy ASC
            """,
            ct,
            ("tid", titleId));

        var copyIds = rows
            .Select(r => r["AssignedCopyId"] is null or DBNull ? (int?)null : Convert.ToInt32(r["AssignedCopyId"]))
            .Where(x => x.HasValue)
            .Select(x => x!.Value)
            .Distinct()
            .ToList();

        var copyInfo = new Dictionary<int, (string RegNo, string Barcode, string Location)>();
        if (copyIds.Count > 0)
        {
            var copyRows = await s.Rows($"""
                SELECT b.IdBanTaiLieu, b.SoDangKyCaBiet, b.MaVach, CONCAT(COALESCE(v.DayKe,''),' / ',COALESCE(v.Ngan,'')) LocationText
                FROM BanTaiLieu b LEFT JOIN ViTriLuuTru v USING(IdViTri)
                WHERE b.IdBanTaiLieu IN ({string.Join(",", copyIds)})
                """, ct);
            foreach (var cr in copyRows)
            {
                copyInfo[Id(cr, "IdBanTaiLieu")] = (
                    cr["SoDangKyCaBiet"]?.ToString() ?? "",
                    cr["MaVach"]?.ToString() ?? "",
                    cr["LocationText"]?.ToString() ?? "");
            }
        }

        var items = new List<StudyReservationItem>();
        foreach (var r in rows)
        {
            var status = r["Status"]?.ToString() ?? "CHO_SACH";
            int? assignedCopyId = r["AssignedCopyId"] is null or DBNull ? null : Convert.ToInt32(r["AssignedCopyId"]);
            var copy = assignedCopyId.HasValue && copyInfo.TryGetValue(assignedCopyId.Value, out var ci)
                ? ci
                : ("", "", "");
            DateTime? readyAt = DateTime.TryParse(r["ReadyAtRaw"]?.ToString(), out var parsedReady) ? parsedReady : null;
            var borrowPurpose = r["BorrowPurpose"]?.ToString() ?? "THONG_THUONG";
            var semesterMonths = Convert.ToInt32(r["SemesterMonths"]);
            var borrowPurposeLabel = r["BorrowPurposeLabel"]?.ToString();
            if (string.IsNullOrWhiteSpace(borrowPurposeLabel))
                borrowPurposeLabel = borrowPurpose == "HOC_TAP_NGHIEN_CUU"
                    ? $"Học tập / nghiên cứu (1 học kỳ · {(semesterMonths > 0 ? semesterMonths : 4)} tháng)"
                    : "Mượn thông thường";
            items.Add(new StudyReservationItem
            {
                ReservationId = Convert.ToInt64(r["ReservationId"]),
                ReservationCode = $"DT-{Convert.ToInt64(r["ReservationId"]):D6}",
                ReaderId = Convert.ToInt32(r["ReaderId"]),
                ReaderCode = r["ReaderCode"]?.ToString() ?? "",
                ReaderName = r["ReaderName"]?.ToString() ?? "",
                TitleId = Convert.ToInt32(r["TitleId"]),
                TitleName = r["TitleName"]?.ToString() ?? "",
                BorrowPurpose = borrowPurpose,
                BorrowPurposeLabel = borrowPurposeLabel,
                SemesterMonths = semesterMonths,
                PurposeNote = r["PurposeNote"]?.ToString() ?? "",
                Status = status,
                StatusLabel = ReservationStatusLabel(status),
                AssignedCopyId = assignedCopyId,
                AssignedRegistrationNumber = copy.Item1,
                AssignedBarcode = copy.Item2,
                AssignedLocationText = copy.Item3,
                CreatedAt = Convert.ToDateTime(r["CreatedAt"]),
                ReadyAt = readyAt
            });
        }

        var positions = new Dictionary<int, int>();
        foreach (var item in items.Where(x => x.Status == "CHO_SACH"))
        {
            positions[item.TitleId] = positions.GetValueOrDefault(item.TitleId) + 1;
            item.QueuePosition = positions[item.TitleId];
        }

        if (readerId.HasValue)
            items = items.Where(x => x.ReaderId == readerId.Value).ToList();
        if (reservationId.HasValue)
            items = items.Where(x => x.ReservationId == reservationId.Value).ToList();
        if (activeOnly)
            items = items.Where(x => x.Status is "CHO_SACH" or "SAN_SANG_NHAN").ToList();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            items = items.Where(x =>
                x.ReservationCode.Contains(k, StringComparison.OrdinalIgnoreCase)
                || x.ReaderCode.Contains(k, StringComparison.OrdinalIgnoreCase)
                || x.ReaderName.Contains(k, StringComparison.OrdinalIgnoreCase)
                || x.TitleName.Contains(k, StringComparison.OrdinalIgnoreCase)
                || x.AssignedRegistrationNumber.Contains(k, StringComparison.OrdinalIgnoreCase)
                || x.ReservationId.ToString().Equals(k, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return items;
    }

    private async Task<List<ReservationTitleLookup>> LookupReservationTitlesAsync(CatalogStore s, string keyword, CancellationToken ct)
    {
        var raw = (keyword ?? "").Trim();
        var term = Term(raw);
        var hasId = int.TryParse(raw, out var exactTitleId);
        var rows = await s.Rows("""
            SELECT t.IdDauTaiLieu TitleId, t.NhanDe TitleName,
                   COUNT(b.IdBanTaiLieu) TotalCopyCount,
                   SUM(CASE WHEN b.TrangThai='SAN_SANG' AND b.TinhTrang<>'HU_HONG' THEN 1 ELSE 0 END) RawAvailableCount,
                   SUM(CASE WHEN b.TrangThai='DANG_MUON' THEN 1 ELSE 0 END) ActiveLoanCopyCount
            FROM DauTaiLieu t
            LEFT JOIN BanTaiLieu b ON b.IdDauTaiLieu=t.IdDauTaiLieu
            WHERE t.LoaiTaiLieu <> 'DO_AN'
              AND (@empty=1
               OR t.NhanDe LIKE @term ESCAPE '!'
               OR (@hasId=1 AND t.IdDauTaiLieu=@tid)
               OR EXISTS (
                   SELECT 1 FROM BanTaiLieu bc
                   WHERE bc.IdDauTaiLieu=t.IdDauTaiLieu
                     AND (bc.SoDangKyCaBiet LIKE @term ESCAPE '!' OR bc.MaVach LIKE @term ESCAPE '!')
               ))
            GROUP BY t.IdDauTaiLieu, t.NhanDe
            HAVING TotalCopyCount > 0
            ORDER BY t.IdDauTaiLieu ASC
            LIMIT 50
            """,
            ct,
            ("empty", string.IsNullOrEmpty(raw) ? 1 : 0),
            ("term", term),
            ("hasId", hasId ? 1 : 0),
            ("tid", exactTitleId));

        var activeReservations = await LoadReservationsAsync(s, activeOnly: true, ct: ct);
        var waitingByTitle = activeReservations
            .Where(r => r.Status == "CHO_SACH")
            .GroupBy(r => r.TitleId)
            .ToDictionary(g => g.Key, g => g.Count());
        var heldByTitle = activeReservations
            .Where(r => r.Status == "SAN_SANG_NHAN")
            .GroupBy(r => r.TitleId)
            .ToDictionary(g => g.Key, g => g.Count());

        return rows.Select(r =>
        {
            var tid = Convert.ToInt32(r["TitleId"]);
            var rawAvail = Convert.ToInt32(r["RawAvailableCount"]);
            var held = heldByTitle.GetValueOrDefault(tid);
            return new ReservationTitleLookup
            {
                TitleId = tid,
                TitleName = r["TitleName"]?.ToString() ?? "",
                TotalCopyCount = Convert.ToInt32(r["TotalCopyCount"]),
                AvailableCopyCount = Math.Max(0, rawAvail - held),
                ActiveLoanCopyCount = Convert.ToInt32(r["ActiveLoanCopyCount"]),
                PendingReservationCount = waitingByTitle.GetValueOrDefault(tid)
            };
        }).ToList();
    }

    private async Task<List<StudyReservationItem>> ListReservationsAsync(CatalogStore s, CirculationQuery q, CancellationToken ct)
    {
        return await LoadReservationsAsync(s, activeOnly: !q.Flag, keyword: q.Keyword, ct: ct);
    }

    private async Task<StudyReservationItem> CreateReservationAsync(CatalogStore s, ReserveStudyCommand cmd, int actor, CancellationToken ct)
    {
        Rules.RequireOpen(Now, true);
        if (cmd.ReaderId <= 0 || cmd.TitleId <= 0)
            throw new ArgumentException("Thiếu thông tin độc giả hoặc đầu tài liệu.");
        var purposeNote = cmd.PurposeNote?.Trim() ?? "";
        if (purposeNote.Length > 300)
            throw new ArgumentException("Ghi chú mục đích mượn tối đa 300 ký tự.");
        var purpose = string.IsNullOrWhiteSpace(cmd.Purpose)
            ? (cmd.SemesterMonths.HasValue ? "HOC_TAP_NGHIEN_CUU" : "THONG_THUONG")
            : cmd.Purpose.Trim().ToUpperInvariant();
        if (purpose is not ("THONG_THUONG" or "HOC_TAP_NGHIEN_CUU"))
            throw new ArgumentException("Mục đích mượn không hợp lệ.");
        int semesterMonths = 0;
        string purposeLabel;
        if (purpose == "HOC_TAP_NGHIEN_CUU")
        {
            semesterMonths = cmd.SemesterMonths ?? Rules.StudyDefaultMonths;
            if (semesterMonths < Rules.StudyDefaultMonths || semesterMonths > Rules.StudyMaxMonths)
                throw new ArgumentException($"Thời hạn mượn học tập/nghiên cứu phải trong khoảng {Rules.StudyDefaultMonths}–{Rules.StudyMaxMonths} tháng (1 học kỳ).");
            purposeLabel = $"Học tập / nghiên cứu (1 học kỳ · {semesterMonths} tháng)";
        }
        else
        {
            if (cmd.SemesterMonths is not null)
                throw new ArgumentException("Mượn thông thường không dùng thời hạn theo học kỳ.");
            purposeLabel = "Mượn thông thường";
        }

        var reader = await Reader(s, cmd.ReaderId, ct);
        await CheckReader(s, reader, false, ct);
        bool student = reader["LoaiDocGia"]?.ToString() == "SINH_VIEN";
        int maxBooks = student ? Rules.StudentMaxBooks : Rules.StaffMaxBooks;

        var copies = await LockTitleCopiesAsync(s, cmd.TitleId, ct);
        var titleMeta = (await s.Rows("SELECT LoaiTaiLieu, NhanDe FROM DauTaiLieu WHERE IdDauTaiLieu=@id", ct, ("id", cmd.TitleId))).Single();
        EnsureBorrowableTitleType(titleMeta["LoaiTaiLieu"]?.ToString(), titleMeta["NhanDe"]?.ToString(), isReservation: true);
        var activeLoans = await s.Rows("SELECT IdDauTaiLieu FROM ChiTietPhieuMuon WHERE IdDocGia=@id AND TrangThai='DANG_MUON'", ct, ("id", cmd.ReaderId));
        if (activeLoans.Any(x => Id(x, "IdDauTaiLieu") == cmd.TitleId))
            throw new InvalidOperationException("Độc giả đang mượn một bản của đầu tài liệu này; không thể đặt trước.");

        var activeReaderReservations = await LoadReservationsAsync(s, readerId: cmd.ReaderId, activeOnly: true, ct: ct);
        if (activeReaderReservations.Any(r => r.TitleId == cmd.TitleId))
            throw new InvalidOperationException("Độc giả đã có lượt đặt trước đang chờ cho đầu tài liệu này.");
        if (activeLoans.Count + activeReaderReservations.Count >= maxBooks)
            throw new InvalidOperationException($"Độc giả đã đạt hạn mức tối đa ({maxBooks} đầu sách gồm đang mượn và đặt trước).");

        var activeTitleReservations = await LoadReservationsAsync(s, titleId: cmd.TitleId, activeOnly: true, ct: ct);
        var heldCopyIds = activeTitleReservations
            .Where(r => r.Status == "SAN_SANG_NHAN" && r.AssignedCopyId.HasValue)
            .Select(r => r.AssignedCopyId!.Value)
            .ToHashSet();

        int unheldAvailable = copies.Count(c =>
            c["TrangThai"]?.ToString() == "SAN_SANG"
            && c["TinhTrang"]?.ToString() != "HU_HONG"
            && !heldCopyIds.Contains(Id(c, "IdBanTaiLieu")));
        if (unheldAvailable > 0)
            throw new InvalidOperationException($"Đầu tài liệu vẫn còn {unheldAvailable} bản sách sẵn sàng; hãy thêm trực tiếp vào phiếu mượn thay vì đặt trước.");

        int onLoanCount = copies.Count(c => c["TrangThai"]?.ToString() == "DANG_MUON");
        if (onLoanCount == 0 && heldCopyIds.Count == 0)
            throw new InvalidOperationException("Đầu tài liệu hiện không có bản sách đang mượn hoặc đang giữ để đặt trước.");

        var now = Now;
        int reservationId = await s.Audit(
            actor,
            "DAT_TRUOC_NGHIEN_CUU",
            "DauTaiLieu",
            cmd.TitleId.ToString(),
            null,
            new
            {
                readerId = cmd.ReaderId,
                titleId = cmd.TitleId,
                borrowPurpose = purpose,
                borrowPurposeLabel = purposeLabel,
                semesterMonths = purpose == "HOC_TAP_NGHIEN_CUU" ? (int?)semesterMonths : null,
                purposeNote,
                createdAt = now
            },
            ct);

        return (await LoadReservationsAsync(s, reservationId: reservationId, ct: ct)).Single();
    }

    private async Task<StudyReservationItem> CancelReservationAsync(CatalogStore s, CancelReservationCommand cmd, int actor, CancellationToken ct)
    {
        if (cmd.ReservationId <= 0) throw new ArgumentException("Mã đặt trước không hợp lệ.");
        var reason = cmd.Reason?.Trim() ?? "";
        if (reason.Length > 300) throw new ArgumentException("Lý do hủy tối đa 300 ký tự.");

        var headerRows = await s.Rows(
            "SELECT KhoaBanGhi FROM NhatKy WHERE IdNhatKy=@id AND HanhDong='DAT_TRUOC_NGHIEN_CUU' AND BangDuLieu='DauTaiLieu'",
            ct,
            ("id", cmd.ReservationId));
        if (headerRows.Count != 1 || !int.TryParse(headerRows[0]["KhoaBanGhi"]?.ToString(), out var titleId))
            throw new KeyNotFoundException("Không tìm thấy phiếu đặt trước nghiên cứu.");

        var copies = await LockTitleCopiesAsync(s, titleId, ct);
        var current = (await LoadReservationsAsync(s, reservationId: cmd.ReservationId, ct: ct)).Single();
        if (current.Status is not ("CHO_SACH" or "SAN_SANG_NHAN"))
            throw new InvalidOperationException("Chỉ hủy được phiếu đặt trước đang chờ sách hoặc đang giữ sách.");

        var now = Now;
        await s.Audit(
            actor,
            "DAT_TRUOC_CAP_NHAT",
            "NhatKy",
            cmd.ReservationId.ToString(),
            new { status = current.Status, assignedCopyId = current.AssignedCopyId },
            new
            {
                status = "DA_HUY",
                titleId,
                readerId = current.ReaderId,
                assignedCopyId = (int?)null,
                loanId = (int?)null,
                note = reason,
                updatedAt = now
            },
            ct);

        if (current.Status == "SAN_SANG_NHAN" && current.AssignedCopyId is int copyId)
        {
            var copyRow = copies.FirstOrDefault(c => Id(c, "IdBanTaiLieu") == copyId);
            if (copyRow is not null && copyRow["TrangThai"]?.ToString() == "SAN_SANG" && copyRow["TinhTrang"]?.ToString() != "HU_HONG")
            {
                await PromoteNextWaitingReservationAsync(s, titleId, copyId, actor, now, ct);
            }
        }

        return (await LoadReservationsAsync(s, reservationId: cmd.ReservationId, ct: ct)).Single();
    }

    private async Task<BorrowReceiptResult> ConfirmReservationLoanAsync(CatalogStore s, ConfirmReservationLoanCommand cmd, int actor, CancellationToken ct)
    {
        Rules.RequireOpen(Now, true);
        if (cmd.ReservationId <= 0) throw new ArgumentException("Mã phiếu đặt trước không hợp lệ.");

        var headerRows = await s.Rows(
            "SELECT KhoaBanGhi, CAST(JSON_UNQUOTE(ChiTiet->'$.after.readerId') AS UNSIGNED) ReaderId FROM NhatKy WHERE IdNhatKy=@id AND HanhDong='DAT_TRUOC_NGHIEN_CUU' AND BangDuLieu='DauTaiLieu'",
            ct,
            ("id", cmd.ReservationId));
        if (headerRows.Count != 1 || !int.TryParse(headerRows[0]["KhoaBanGhi"]?.ToString(), out var titleId))
            throw new KeyNotFoundException("Không tìm thấy phiếu đặt trước.");
        int readerId = Convert.ToInt32(headerRows[0]["ReaderId"]);

        var reader = await Reader(s, readerId, ct);
        await CheckReader(s, reader, false, ct, fulfillingReservations: 1);
        bool student = reader["LoaiDocGia"]?.ToString() == "SINH_VIEN";
        int maxBooks = student ? Rules.StudentMaxBooks : Rules.StaffMaxBooks;

        await LockTitleCopiesAsync(s, titleId, ct);
        var res = (await LoadReservationsAsync(s, reservationId: cmd.ReservationId, ct: ct)).Single();
        if (res.Status == "CHO_SACH")
            throw new InvalidOperationException($"Phiếu {res.ReservationCode} vẫn đang chờ sách trả về (hàng đợi #{res.QueuePosition}); chưa thể cho mượn.");
        if (res.Status != "SAN_SANG_NHAN" || res.AssignedCopyId is not int copyId)
            throw new InvalidOperationException($"Phiếu {res.ReservationCode} không ở trạng thái sẵn sàng nhận sách ({res.StatusLabel}).");

        var copyRows = await s.Rows("SELECT b.*, d.NhanDe, d.LoaiTaiLieu FROM BanTaiLieu b JOIN DauTaiLieu d USING(IdDauTaiLieu) WHERE b.IdBanTaiLieu=@id FOR UPDATE", ct, ("id", copyId));
        if (copyRows.Count != 1 || copyRows[0]["TrangThai"]?.ToString() != "SAN_SANG" || copyRows[0]["TinhTrang"]?.ToString() == "HU_HONG")
            throw new InvalidOperationException("Bản sách giữ cho phiếu đặt trước hiện không sẵn sàng.");
        EnsureBorrowableTitleType(copyRows[0]["LoaiTaiLieu"]?.ToString(), copyRows[0]["NhanDe"]?.ToString(), isReservation: true);

        var activeLoans = await s.Rows("SELECT IdDauTaiLieu FROM ChiTietPhieuMuon WHERE IdDocGia=@id AND TrangThai='DANG_MUON'", ct, ("id", readerId));
        if (activeLoans.Any(x => Id(x, "IdDauTaiLieu") == titleId))
            throw new InvalidOperationException("Độc giả đang mượn một bản của đầu tài liệu này.");
        var activeReservations = await LoadReservationsAsync(s, readerId: readerId, activeOnly: true, ct: ct);
        int otherReservations = activeReservations.Count(r => r.ReservationId != res.ReservationId);
        if (activeLoans.Count + 1 + otherReservations > maxBooks)
            throw new InvalidOperationException("Tổng số sách đang mượn và đặt trước vượt hạn mức độc giả.");

        DateTime now = Now;
        int? semesterMonths = res.BorrowPurpose == "HOC_TAP_NGHIEN_CUU"
            ? (res.SemesterMonths >= Rules.StudyDefaultMonths && res.SemesterMonths <= Rules.StudyMaxMonths ? res.SemesterMonths : Rules.StudyDefaultMonths)
            : null;
        DateTime due = semesterMonths.HasValue
            ? CirculationRules.EndOfDay(now.AddMonths(semesterMonths.Value))
            : CirculationRules.EndOfDay(now.AddDays(student ? Rules.StandardStudentDays : Rules.StandardStaffDays));

        int loanId = await s.Execute("INSERT INTO PhieuMuon(IdDocGia,IdThuThu,ThoiDiemMuon) VALUES(@reader,@actor,@now)", ct, ("reader", readerId), ("actor", actor), ("now", now));
        int detailId = await s.Execute("INSERT INTO ChiTietPhieuMuon(IdPhieuMuon,IdDocGia,IdBanTaiLieu,IdDauTaiLieu,HanTra) VALUES(@loan,@reader,@copy,@title,@due)", ct, ("loan", loanId), ("reader", readerId), ("copy", copyId), ("title", titleId), ("due", due));
        await s.Execute("UPDATE BanTaiLieu SET TrangThai='DANG_MUON' WHERE IdBanTaiLieu=@id", ct, ("id", copyId));

        await s.Audit(
            actor,
            "DAT_TRUOC_CAP_NHAT",
            "NhatKy",
            res.ReservationId.ToString(),
            new { status = res.Status, assignedCopyId = res.AssignedCopyId },
            new
            {
                status = "DA_MUON",
                titleId,
                readerId,
                assignedCopyId = copyId,
                loanId,
                readyAt = res.ReadyAt,
                note = $"Đã xác nhận phiếu {res.ReservationCode} thành phiếu mượn #{loanId}",
                updatedAt = now
            },
            ct);

        var result = new BorrowReceiptResult
        {
            LoanId = loanId,
            ReaderId = readerId,
            ReaderCode = reader["MaDinhDanhTruong"]!.ToString(),
            ReaderName = reader["HoTen"]!.ToString(),
            BorrowedAt = now,
            BorrowPurpose = res.BorrowPurpose,
            BorrowPurposeLabel = res.BorrowPurposeLabel,
            SemesterMonths = semesterMonths,
            PurposeNote = res.PurposeNote,
            Items =
            [
                new BorrowReceiptItem
                {
                    DetailId = detailId,
                    Barcode = copyRows[0]["MaVach"]!.ToString(),
                    RegistrationNumber = copyRows[0]["SoDangKyCaBiet"]!.ToString(),
                    TitleName = copyRows[0]["NhanDe"]!.ToString(),
                    DueDate = due
                }
            ]
        };
        await s.Audit(actor, "MUON_SACH", "PhieuMuon", loanId.ToString(), null, result, ct);
        return result;
    }

    private static async Task<StudyReservationItem?> PromoteNextWaitingReservationAsync(
        CatalogStore s,
        int titleId,
        int copyId,
        int actor,
        DateTime now,
        CancellationToken ct)
    {
        var waiting = (await LoadReservationsAsync(s, titleId: titleId, activeOnly: true, ct: ct))
            .Where(r => r.Status == "CHO_SACH")
            .OrderBy(r => r.ReservationId)
            .FirstOrDefault();
        if (waiting is null) return null;

        await s.Audit(
            actor,
            "DAT_TRUOC_CAP_NHAT",
            "NhatKy",
            waiting.ReservationId.ToString(),
            new { status = "CHO_SACH", assignedCopyId = (int?)null },
            new
            {
                status = "SAN_SANG_NHAN",
                titleId,
                readerId = waiting.ReaderId,
                assignedCopyId = copyId,
                readyAt = now,
                loanId = (int?)null,
                note = "Sách đã trả về; giữ cho bạn đọc đặt trước.",
                updatedAt = now
            },
            ct);

        return (await LoadReservationsAsync(s, reservationId: waiting.ReservationId, ct: ct)).Single();
    }
}
