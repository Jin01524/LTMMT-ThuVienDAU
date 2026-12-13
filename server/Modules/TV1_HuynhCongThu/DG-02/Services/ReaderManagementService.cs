using MySql.Data.MySqlClient;
using ThuVienDAU.Configuration;
using ThuVienDAU.Data;
using ThuVienDAU.Models;
using ThuVienDAU.Server.Services;

namespace ThuVienDAU.Server.Modules.TV1_HuynhCongThu.DG;

public sealed class ReaderManagementService(DatabaseOptions options, AuthenticationService authentication)
{
    private readonly MySqlConnectionFactory connectionFactory = new(options);

    private const string ReaderProfileSelectSql = @"
        SELECT d.IdDocGia, d.MaDinhDanhTruong, d.HoTen, d.LoaiDocGia,
               k.TenKhoa, n.TenNganh, d.TrangThaiHoSo, d.DuocMuon,
               d.KhoaDen, d.LyDoKhoa,
               (SELECT COUNT(*) FROM ChiTietPhieuMuon c
                WHERE c.IdDocGia=d.IdDocGia AND c.TrangThai='DANG_MUON'),
               (SELECT COUNT(*) FROM ViPham v
                WHERE v.IdDocGia=d.IdDocGia AND v.TrangThai='CHUA_XU_LY')
        FROM DocGia d
        LEFT JOIN Khoa k ON k.IdKhoa=d.IdKhoa
        LEFT JOIN NganhDaoTao n ON n.MaNganh=d.MaNganh";

    private static async Task<List<ReaderProfile>> ReadProfilesAsync(MySqlCommand command, CancellationToken cancellationToken)
    {
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var results = new List<ReaderProfile>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new ReaderProfile(
                reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.GetString(6), reader.GetBoolean(7),
                reader.IsDBNull(8) ? null : reader.GetDateTime(8),
                reader.IsDBNull(9) ? null : reader.GetString(9),
                reader.GetInt32(10), reader.GetInt32(11)));
        }
        return results;
    }

    public async Task<IReadOnlyList<ReaderProfile>> SearchAsync(
        string sessionId, string query, CancellationToken cancellationToken)
    {
        await RequireStaff(sessionId,cancellationToken);
        var term = query?.Trim()??"";
        if (term.Length == 1 || term.Length > 100)
        {
            throw new ArgumentException("Nhập ít nhất 2 ký tự mã thẻ hoặc họ tên để tra cứu, hoặc để trống để xem danh sách.");
        }

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await AutoUnlockExpiredSuspensionsAsync(connection, null, null, DateTime.UtcNow.AddHours(7), cancellationToken);
        using var command = connection.CreateCommand();
        var filterSql = term.Length == 0 ? "" : "WHERE d.MaDinhDanhTruong LIKE @term OR d.HoTen LIKE @term";
        command.CommandText = $"{ReaderProfileSelectSql} {filterSql} ORDER BY d.IdDocGia ASC LIMIT 1000";
        if (term.Length > 0) command.Parameters.AddWithValue("@term", $"%{term}%");
        return await ReadProfilesAsync(command, cancellationToken);
    }

    public async Task<ReaderFormOptions> GetFormOptionsAsync(string sessionId, CancellationToken cancellationToken)
    {
        await RequireStaff(sessionId, cancellationToken);
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        var faculties = new List<ReaderFacultyOption>();
        using (var facultyCmd = new MySqlCommand("SELECT IdKhoa, MaKhoa, TenKhoa FROM Khoa ORDER BY IdKhoa ASC", connection))
        await using (var reader = await facultyCmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
                faculties.Add(new ReaderFacultyOption(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
        }
        var majors = new List<ReaderMajorOption>();
        using (var majorCmd = new MySqlCommand("SELECT MaNganh, IdKhoa, TenNganh FROM NganhDaoTao ORDER BY MaNganh ASC", connection))
        await using (var reader = await majorCmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
                majors.Add(new ReaderMajorOption(reader.GetString(0), reader.GetInt32(1), reader.GetString(2)));
        }
        var (minDays, maxDays) = await ReadSuspensionRangeAsync(cancellationToken);
        return new ReaderFormOptions(faculties, majors, minDays, maxDays);
    }

    private static async Task<(int MinDays, int MaxDays)> ReadSuspensionRangeAsync(CancellationToken ct)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(await BusinessConfigurationFile.ReadAsync(ct));
            if (doc.RootElement.TryGetProperty("DinhChiSinhVien", out var s))
            {
                var min = s.TryGetProperty("SoNgayToiThieu", out var m1) ? m1.GetInt32() : 7;
                var max = s.TryGetProperty("SoNgayToiDa", out var m2) ? m2.GetInt32() : 28;
                return (Math.Max(1, min), Math.Max(min, max));
            }
        }
        catch { }
        return (7, 28);
    }

    private static DateTime? ComputeBlockedUntil(bool canBorrow, int? suspensionDays, int minDays, int maxDays)
    {
        if (canBorrow || suspensionDays is null) return null;
        if (suspensionDays < minDays || suspensionDays > maxDays)
            throw new ArgumentException($"Số ngày đình chỉ phải trong khoảng {minDays}–{maxDays} ngày.");
        return DateTime.UtcNow.AddHours(7).Date.AddDays(suspensionDays.Value + 1).AddSeconds(-1);
    }

    public async Task<ReaderProfile> UpdateReaderAsync(ReaderUpdateRequest request, CancellationToken cancellationToken)
    {
        var librarian = await RequireLibrarian(request.SessionId, cancellationToken);
        if (request.ReaderId <= 0) throw new ArgumentException("Mã hồ sơ độc giả không hợp lệ.");
        var name = request.Name?.Trim() ?? "";
        if (name.Length is < 1 or > 200) throw new ArgumentException("Họ tên bắt buộc và tối đa 200 ký tự.");
        var readerType = request.ReaderType?.Trim() ?? "";
        if (readerType is not ("SINH_VIEN" or "CAN_BO" or "GIANG_VIEN" or "TRO_GIANG" or "CNV"))
            throw new ArgumentException("Đối tượng độc giả không hợp lệ.");
        var profileStatus = request.ProfileStatus?.Trim() ?? "";
        if (profileStatus is not ("HOAT_DONG" or "NGUNG_HOAT_DONG"))
            throw new ArgumentException("Trạng thái hồ sơ không hợp lệ.");
        var majorCode = string.IsNullOrWhiteSpace(request.MajorCode) ? null : request.MajorCode.Trim();
        if (majorCode is not null && readerType != "SINH_VIEN")
            throw new ArgumentException("Ngành đào tạo chỉ áp dụng cho sinh viên.");
        var reason = request.Reason?.Trim() ?? "";
        if (reason.Length > 300) throw new ArgumentException("Lý do tối đa 300 ký tự.");
        if (request.CanBorrow && request.SuspensionDays is not null)
            throw new ArgumentException("Không chọn số ngày đình chỉ khi đang mở quyền mượn.");
        var (minDays, maxDays) = await ReadSuspensionRangeAsync(cancellationToken);
        var requestedBlockedUntil = ComputeBlockedUntil(request.CanBorrow, request.SuspensionDays, minDays, maxDays);

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var now = DateTime.UtcNow.AddHours(7);
            await AutoUnlockExpiredSuspensionsAsync(connection, (MySqlTransaction)transaction, request.ReaderId, now, cancellationToken);
            var effectiveFacultyId = request.FacultyId;
            if (effectiveFacultyId.HasValue)
            {
                using var facultyCmd = new MySqlCommand("SELECT COUNT(*) FROM Khoa WHERE IdKhoa=@id", connection, (MySqlTransaction)transaction);
                facultyCmd.Parameters.AddWithValue("@id", effectiveFacultyId.Value);
                if (Convert.ToInt32(await facultyCmd.ExecuteScalarAsync(cancellationToken)) == 0)
                    throw new KeyNotFoundException("Không tìm thấy khoa trong danh mục.");
            }
            if (majorCode is not null)
            {
                using var majorCmd = new MySqlCommand("SELECT IdKhoa FROM NganhDaoTao WHERE MaNganh=@code", connection, (MySqlTransaction)transaction);
                majorCmd.Parameters.AddWithValue("@code", majorCode);
                var majorFaculty = await majorCmd.ExecuteScalarAsync(cancellationToken);
                if (majorFaculty is null or DBNull) throw new KeyNotFoundException("Không tìm thấy ngành đào tạo trong danh mục.");
                var expectedFacultyId = Convert.ToInt32(majorFaculty);
                if (effectiveFacultyId.HasValue && effectiveFacultyId.Value != expectedFacultyId)
                    throw new ArgumentException("Ngành đào tạo không thuộc khoa đã chọn.");
                effectiveFacultyId ??= expectedFacultyId;
            }

            string oldName, oldType, oldStatus;
            int? oldFacultyId;
            string? oldMajorCode, oldReason;
            DateTime? oldBlockedUntil;
            bool currentlyAllowed;
            int overdueLoans, unresolvedFines;

            using (var lockCmd = new MySqlCommand(@"
                SELECT d.HoTen, d.LoaiDocGia, d.IdKhoa, d.MaNganh, d.TrangThaiHoSo,
                       d.DuocMuon, d.KhoaDen, d.LyDoKhoa,
                       (SELECT COUNT(*) FROM ChiTietPhieuMuon c WHERE c.IdDocGia=d.IdDocGia AND c.TrangThai='DANG_MUON' AND c.HanTra<@now),
                       (SELECT COUNT(*) FROM ViPham v WHERE v.IdDocGia=d.IdDocGia AND v.TrangThai='CHUA_XU_LY')
                FROM DocGia d WHERE d.IdDocGia=@readerId FOR UPDATE", connection, (MySqlTransaction)transaction))
            {
                lockCmd.Parameters.AddWithValue("@readerId", request.ReaderId);
                lockCmd.Parameters.AddWithValue("@now", now);
                await using var reader = await lockCmd.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                    throw new KeyNotFoundException("Không tìm thấy hồ sơ độc giả.");
                oldName = reader.GetString(0);
                oldType = reader.GetString(1);
                oldFacultyId = reader.IsDBNull(2) ? null : reader.GetInt32(2);
                oldMajorCode = reader.IsDBNull(3) ? null : reader.GetString(3);
                oldStatus = reader.GetString(4);
                currentlyAllowed = reader.GetBoolean(5);
                oldBlockedUntil = reader.IsDBNull(6) ? null : reader.GetDateTime(6);
                oldReason = reader.IsDBNull(7) ? null : reader.GetString(7);
                overdueLoans = reader.GetInt32(8);
                unresolvedFines = reader.GetInt32(9);
            }

            if (!request.CanBorrow && reason.Length == 0)
                throw new ArgumentException("Nhập lý do từ 1 đến 300 ký tự khi khóa quyền mượn.");
            if (request.CanBorrow && !currentlyAllowed)
            {
                if (reason.Length == 0)
                    throw new ArgumentException("Nhập lý do từ 1 đến 300 ký tự khi mở quyền mượn.");
                if (overdueLoans > 0 || unresolvedFines > 0)
                    throw new InvalidOperationException(
                        $"Chưa thể mở quyền mượn: còn {overdueLoans} bản đang mượn quá hạn và {unresolvedFines} vi phạm chưa xử lý.");
            }

            var newBlockedUntil = request.CanBorrow
                ? (DateTime?)null
                : (request.SuspensionDays is not null
                    ? requestedBlockedUntil
                    : (request.CanBorrow == currentlyAllowed ? oldBlockedUntil : null));
            var newReason = request.CanBorrow ? null : reason;
            var borrowChanged = request.CanBorrow != currentlyAllowed
                || !Nullable.Equals(newBlockedUntil, oldBlockedUntil)
                || !string.Equals(newReason, oldReason, StringComparison.Ordinal);

            using (var updateCmd = new MySqlCommand(@"
                UPDATE DocGia
                SET HoTen=@name,
                    LoaiDocGia=@type,
                    IdKhoa=@facultyId,
                    MaNganh=@majorCode,
                    TrangThaiHoSo=@status,
                    DuocMuon=@canBorrow,
                    KhoaDen=@blockedUntil,
                    LyDoKhoa=@reason,
                    IdNguoiDoiQuyen=CASE WHEN @borrowChanged=1 THEN @managerId ELSE IdNguoiDoiQuyen END
                WHERE IdDocGia=@readerId", connection, (MySqlTransaction)transaction))
            {
                updateCmd.Parameters.AddWithValue("@name", name);
                updateCmd.Parameters.AddWithValue("@type", readerType);
                updateCmd.Parameters.AddWithValue("@facultyId", (object?)effectiveFacultyId ?? DBNull.Value);
                updateCmd.Parameters.AddWithValue("@majorCode", (object?)majorCode ?? DBNull.Value);
                updateCmd.Parameters.AddWithValue("@status", profileStatus);
                updateCmd.Parameters.AddWithValue("@canBorrow", request.CanBorrow);
                updateCmd.Parameters.AddWithValue("@blockedUntil", (object?)newBlockedUntil ?? DBNull.Value);
                updateCmd.Parameters.AddWithValue("@reason", (object?)newReason ?? DBNull.Value);
                updateCmd.Parameters.AddWithValue("@borrowChanged", borrowChanged ? 1 : 0);
                updateCmd.Parameters.AddWithValue("@managerId", librarian.AccountId);
                updateCmd.Parameters.AddWithValue("@readerId", request.ReaderId);
                await updateCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            if (oldName != name || oldType != readerType || oldFacultyId != effectiveFacultyId || oldMajorCode != majorCode || oldStatus != profileStatus)
            {
                using var auditCmd = new MySqlCommand(@"
                    INSERT INTO NhatKy(IdTaiKhoan,HanhDong,BangDuLieu,KhoaBanGhi,ChiTiet)
                    VALUES(@actor,'CAP_NHAT_DOC_GIA','DocGia',@readerId,
                        JSON_OBJECT('HoTen',@name,'LoaiDocGia',@type,'IdKhoa',@facultyId,'MaNganh',@majorCode,'TrangThaiHoSo',@status))",
                    connection, (MySqlTransaction)transaction);
                auditCmd.Parameters.AddWithValue("@actor", librarian.AccountId);
                auditCmd.Parameters.AddWithValue("@readerId", request.ReaderId);
                auditCmd.Parameters.AddWithValue("@name", name);
                auditCmd.Parameters.AddWithValue("@type", readerType);
                auditCmd.Parameters.AddWithValue("@facultyId", (object?)effectiveFacultyId ?? DBNull.Value);
                auditCmd.Parameters.AddWithValue("@majorCode", (object?)majorCode ?? DBNull.Value);
                auditCmd.Parameters.AddWithValue("@status", profileStatus);
                await auditCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            using var reloadCmd = new MySqlCommand($"{ReaderProfileSelectSql} WHERE d.IdDocGia=@readerId", connection);
            reloadCmd.Parameters.AddWithValue("@readerId", request.ReaderId);
            return (await ReadProfilesAsync(reloadCmd, cancellationToken)).Single();
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<BorrowPermissionResult> SetBorrowPermissionAsync(
        int readerId, BorrowPermissionRequest request, CancellationToken cancellationToken)
    {
        var librarian = await RequireLibrarian(request.SessionId,cancellationToken);
        var reason = request.Reason?.Trim()??"";
        if (reason.Length == 0 || reason.Length > 300)
        {
            throw new ArgumentException("Nhập lý do từ 1 đến 300 ký tự.");
        }
        if (readerId <= 0)
        {
            throw new ArgumentException("Mã hồ sơ độc giả không hợp lệ.");
        }
        if (request.CanBorrow && request.SuspensionDays is not null)
            throw new ArgumentException("Không chọn số ngày đình chỉ khi đang mở quyền mượn.");
        var (minDays, maxDays) = await ReadSuspensionRangeAsync(cancellationToken);
        var requestedBlockedUntil = ComputeBlockedUntil(request.CanBorrow, request.SuspensionDays, minDays, maxDays);

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var now = DateTime.UtcNow.AddHours(7);
            await AutoUnlockExpiredSuspensionsAsync(connection, (MySqlTransaction)transaction, readerId, now, cancellationToken);
            using var command = connection.CreateCommand();
            command.Transaction = (MySqlTransaction)transaction;
            command.CommandText = @"
                SELECT d.DuocMuon,
                       (SELECT COUNT(*) FROM ChiTietPhieuMuon c
                        WHERE c.IdDocGia=d.IdDocGia AND c.TrangThai='DANG_MUON' AND c.HanTra<@now),
                       (SELECT COUNT(*) FROM ViPham v
                        WHERE v.IdDocGia=d.IdDocGia AND v.TrangThai='CHUA_XU_LY')
                FROM DocGia d WHERE d.IdDocGia=@readerId FOR UPDATE";
            command.Parameters.AddWithValue("@readerId", readerId);
            command.Parameters.AddWithValue("@now", now);
            bool currentlyAllowed;
            int overdueLoans;
            int unresolvedFines;
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new KeyNotFoundException("Không tìm thấy hồ sơ độc giả.");
                }
                currentlyAllowed = reader.GetBoolean(0);
                overdueLoans = reader.GetInt32(1);
                unresolvedFines = reader.GetInt32(2);
            }

            if (request.CanBorrow && (overdueLoans > 0 || unresolvedFines > 0))
            {
                throw new InvalidOperationException(
                    $"Chưa thể mở quyền mượn: còn {overdueLoans} bản đang mượn quá hạn và {unresolvedFines} vi phạm chưa xử lý.");
            }

            if (currentlyAllowed == request.CanBorrow && Nullable.Equals(requestedBlockedUntil, null))
            {
                await transaction.CommitAsync(cancellationToken);
                return new BorrowPermissionResult(readerId, currentlyAllowed, null, null, overdueLoans, unresolvedFines);
            }

            command.Parameters.Clear();
            command.CommandText = @"
                UPDATE DocGia
                SET DuocMuon=@canBorrow,
                    KhoaDen=@blockedUntil,
                    LyDoKhoa=CASE WHEN @canBorrow=0 THEN @reason ELSE NULL END,
                    IdNguoiDoiQuyen=@managerId
                WHERE IdDocGia=@readerId";
            command.Parameters.AddWithValue("@canBorrow", request.CanBorrow);
            command.Parameters.AddWithValue("@blockedUntil", (object?)requestedBlockedUntil ?? DBNull.Value);
            command.Parameters.AddWithValue("@reason", reason);
            command.Parameters.AddWithValue("@managerId", librarian.AccountId);
            command.Parameters.AddWithValue("@readerId", readerId);
            await command.ExecuteNonQueryAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return new BorrowPermissionResult(
                readerId, request.CanBorrow, requestedBlockedUntil, request.CanBorrow ? null : reason, overdueLoans, unresolvedFines);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static async Task AutoUnlockExpiredSuspensionsAsync(
        MySqlConnection connection, MySqlTransaction? transaction, int? readerId, DateTime now, CancellationToken ct)
    {
        var filter = readerId.HasValue ? "AND IdDocGia=@readerId" : "";
        using var findCmd = new MySqlCommand($@"
            SELECT IdDocGia FROM DocGia
            WHERE DuocMuon=0 AND KhoaDen IS NOT NULL AND KhoaDen<=@now {filter}", connection, transaction);
        findCmd.Parameters.AddWithValue("@now", now);
        if (readerId.HasValue) findCmd.Parameters.AddWithValue("@readerId", readerId.Value);
        var expiredIds = new List<int>();
        await using (var r = await findCmd.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct)) expiredIds.Add(r.GetInt32(0));
        if (expiredIds.Count == 0) return;

        using var unlockCmd = new MySqlCommand($@"
            UPDATE DocGia
            SET DuocMuon=1, KhoaDen=NULL, LyDoKhoa=NULL
            WHERE DuocMuon=0 AND KhoaDen IS NOT NULL AND KhoaDen<=@now {filter}", connection, transaction);
        unlockCmd.Parameters.AddWithValue("@now", now);
        if (readerId.HasValue) unlockCmd.Parameters.AddWithValue("@readerId", readerId.Value);
        await unlockCmd.ExecuteNonQueryAsync(ct);

        foreach (var id in expiredIds)
        {
            using var auditCmd = new MySqlCommand(@"
                INSERT INTO NhatKy(IdTaiKhoan,HanhDong,BangDuLieu,KhoaBanGhi,ChiTiet)
                VALUES(NULL,'MO_KHOA_MUON_TU_DONG','DocGia',@id,JSON_OBJECT('LyDo','Hết thời hạn đình chỉ'))", connection, transaction);
            auditCmd.Parameters.AddWithValue("@id", id.ToString());
            await auditCmd.ExecuteNonQueryAsync(ct);
        }
    }

    private async Task<SessionInfo> RequireStaff(string sessionId,CancellationToken cancellationToken)
    {
        var session=await authentication.ValidateSessionAsync(sessionId,cancellationToken);
        if (session.Role is not ("QUAN_TRI" or "QUAN_LY_THU_VIEN" or "BIEN_MUC" or "THU_THU"))
        {
            throw new UnauthorizedAccessException("Cần đăng nhập bằng tài khoản nhân viên để tra cứu độc giả.");
        }
        return session;
    }

    private async Task<SessionInfo> RequireLibrarian(string sessionId,CancellationToken cancellationToken)
    {
        var session=await authentication.ValidateSessionAsync(sessionId,cancellationToken);
        if (session.Role != "THU_THU")
        {
            throw new UnauthorizedAccessException("Chỉ Thủ thư được khóa hoặc mở quyền mượn.");
        }
        return session;
    }
}
