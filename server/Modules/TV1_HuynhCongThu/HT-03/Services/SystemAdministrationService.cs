using System.Text.Json;
using System.Text.Json.Nodes;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MySql.Data.MySqlClient;
using ThuVienDAU.Configuration;
using ThuVienDAU.Data;
using ThuVienDAU.Models;
using ThuVienDAU.Server.Services;

namespace ThuVienDAU.Server.Modules.TV1_HuynhCongThu.HT;

public sealed class SystemAdministrationService(DatabaseOptions options, AuthenticationService authentication)
{
    private readonly MySqlConnectionFactory connectionFactory = new(options);
    private static readonly SemaphoreSlim CalendarLock = new(1, 1);
    private static string ConfigurationPath => BusinessConfigurationFile.Path;

    public async Task<SystemConfigurationInfo> GetConfigurationAsync(string sessionId,CancellationToken cancellationToken)
    {
        await RequireStaff(sessionId,cancellationToken);
        var path = ConfigurationPath;
        if (!File.Exists(path))
        {
            throw new InvalidOperationException("Không tìm thấy file cấu hình Cau_hinh_du_an.json cạnh server.");
        }

        return DescribeConfiguration(await BusinessConfigurationFile.ReadAsync(cancellationToken));
    }

    private static string Revision(string json) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));

    private static SystemConfigurationInfo DescribeConfiguration(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var pending = new List<string>();
        if (!root.TryGetProperty("DaXacNhanLichMienPhat", out var confirmed) || !confirmed.GetBoolean())
        {
            pending.Add("Lịch lễ/Tết miễn phạt chưa được xác nhận; chưa tự chốt tiền phạt quá hạn sinh viên.");
        }
        pending.Add("Quy tắc mượn, gia hạn không giới hạn số lần (+10 ngày thường / +5 tháng học), đình chỉ và bồi thường đang áp dụng theo cấu hình hiện tại.");
        pending.Add("Thông tin Năm in / ISBN / Số ấn bản bộ DDC23 bản in hiện để trống (tùy chọn).");
        return new SystemConfigurationInfo(json, pending, Revision(json));
    }

    private static readonly string[] OrderedDayKeys =
        ["ThuHai", "ThuBa", "ThuTu", "ThuNam", "ThuSau", "ThuBay", "ChuNhat"];

    public async Task<SystemConfigurationInfo> SaveBorrowRulesAsync(
        string sessionId, BorrowRulesUpdate update, CancellationToken ct)
    {
        var actor = await RequireAuditor(sessionId, ct);
        if (update.StudentMaxBooks is < 1 or > 20 || update.StaffMaxBooks is < 1 or > 20)
            throw new ArgumentException("Số đầu sách tối đa phải từ 1 đến 20.");
        if (update.StudentLoanDays is < 1 or > 365 || update.StaffLoanDays is < 1 or > 365)
            throw new ArgumentException("Thời hạn mượn thông thường phải từ 1 đến 365 ngày.");
        if (update.StudentDailyFine is < 0 or > 1000000 || update.StaffDailyFine is < 0 or > 1000000)
            throw new ArgumentException("Mức phạt quá hạn mỗi ngày phải từ 0 đến 1.000.000 đồng.");
        if (update.StudyDefaultMonths is < 1 or > 12 || update.StudyMaxMonths < update.StudyDefaultMonths || update.StudyMaxMonths > 12)
            throw new ArgumentException("Thời hạn học tập/nghiên cứu (1 học kỳ) phải từ 1 đến 12 tháng và mặc định <= tối đa.");
        if (update.RenewMaxNormalDays is < 1 or > 365 || update.RenewMaxStudyMonths is < 1 or > 12)
            throw new ArgumentException("Thời hạn gia hạn tối đa mỗi lần không hợp lệ (1–365 ngày / 1–12 tháng).");
        if (update.MinSuspensionDays is < 1 or > 365 || update.MaxSuspensionDays < update.MinSuspensionDays || update.MaxSuspensionDays > 365)
            throw new ArgumentException("Khung ngày đình chỉ phải từ 1 đến 365 ngày và tối thiểu <= tối đa.");
        if (update.LostBookPriceMultiplier is < 1 or > 10 || update.ReplacementTechFee is < 0 or > 10000000)
            throw new ArgumentException("Hệ số bồi thường (1–10) hoặc phí kỹ thuật đền sách không hợp lệ.");

        return await UpdateConfigurationAsync("CAU_HINH_QUY_TAC_MUON", "QuyTacMuon", actor.AccountId, update.Revision, root =>
        {
            var beforeSnap = new
            {
                Muon = root["Muon"]?.DeepClone(),
                GiaHan = root["GiaHan"]?.DeepClone(),
                DinhChiSinhVien = root["DinhChiSinhVien"]?.DeepClone(),
                BoiThuong = root["BoiThuong"]?.DeepClone()
            };
            var borrowObj = root["Muon"]?.AsObject() ?? new JsonObject();
            root["Muon"] = borrowObj;
            borrowObj["SinhVien"] = new JsonObject
            {
                ["SoDauSachToiDa"] = update.StudentMaxBooks,
                ["SoNgayMuon"] = update.StudentLoanDays,
                ["MucPhatNgay"] = update.StudentDailyFine
            };
            borrowObj["CanBoGiangVien"] = new JsonObject
            {
                ["SoDauSachToiDa"] = update.StaffMaxBooks,
                ["SoNgayMuon"] = update.StaffLoanDays,
                ["MucPhatNgay"] = update.StaffDailyFine
            };
            borrowObj["HocTapNghienCuu"] = new JsonObject
            {
                ["ThoiHanMacDinhThang"] = update.StudyDefaultMonths,
                ["ThoiHanToiDaThang"] = update.StudyMaxMonths
            };
            root["GiaHan"] = new JsonObject
            {
                ["ChonHanMoiTaiQuay"] = true,
                ["XacNhanKhongCoNguoiKhacDangKy"] = update.RequireNoOtherRequest,
                ["ToiDaNgayMuonThuong"] = update.RenewMaxNormalDays,
                ["ToiDaThangMuonHoc"] = update.RenewMaxStudyMonths
            };
            root["DinhChiSinhVien"] = new JsonObject
            {
                ["SoNgayToiThieu"] = update.MinSuspensionDays,
                ["SoNgayToiDa"] = update.MaxSuspensionDays
            };
            root["BoiThuong"] = new JsonObject
            {
                ["HeSoGiaBia"] = update.LostBookPriceMultiplier,
                ["PhiKyThuatDenSach"] = update.ReplacementTechFee
            };
            return JsonSerializer.Serialize(new { Before = beforeSnap, After = update });
        }, ct);
    }

    public async Task<SystemConfigurationInfo> SaveHolidayCalendarAsync(
        string sessionId, HolidayCalendarUpdate calendar, CancellationToken ct)
    {
        var actor = await RequireAuditor(sessionId, ct);
        if (calendar.Dates is null || calendar.Dates.Length > 10000)
            throw new ArgumentException("Danh sách ngày lễ/Tết không hợp lệ hoặc vượt 10.000 ngày.");
        var days = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var date in calendar.Dates)
        {
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                throw new ArgumentException("Ngày lễ/Tết phải là ngày hợp lệ, định dạng yyyy-MM-dd.");
            if (!days.Add(date)) throw new ArgumentException("Danh sách ngày lễ/Tết có ngày trùng nhau.");
        }

        return await UpdateConfigurationAsync("CAU_HINH_NGAY_LE_TET", "NgayLeTetMienPhat", actor.AccountId, calendar.Revision, root =>
        {
            var previousDates = root["NgayLeTetMienPhat"]?.DeepClone();
            var previousConfirmed = root["DaXacNhanLichMienPhat"]?.GetValue<bool>() ?? false;
            root["NgayLeTetMienPhat"] = new JsonArray(days.Select(d => (JsonNode?)JsonValue.Create(d)).ToArray());
            root["DaXacNhanLichMienPhat"] = calendar.Confirmed;
            return JsonSerializer.Serialize(new
            {
                Before = new { Dates = previousDates, Confirmed = previousConfirmed },
                After = new { Dates = days, Confirmed = calendar.Confirmed }
            });
        }, ct);
    }

    public async Task<SystemConfigurationInfo> SaveOpeningHoursAsync(
        string sessionId, OpeningHoursUpdate update, CancellationToken ct)
    {
        var actor = await RequireAuditor(sessionId, ct);
        if (update.Days is null || update.Days.Length != OrderedDayKeys.Length)
            throw new ArgumentException("Cần cấu hình đầy đủ 7 ngày trong tuần (Thứ Hai đến Chủ Nhật).");
        if (update.StopBorrowMinutesBeforeClose is < 0 or > 120)
            throw new ArgumentException("Số phút ngừng nhận mượn trước giờ đóng cửa phải từ 0 đến 120 phút.");

        var byDay = new Dictionary<string, OpeningHoursDayUpdate>(StringComparer.Ordinal);
        foreach (var day in update.Days)
        {
            if (day is null || !OrderedDayKeys.Contains(day.DayKey) || !byDay.TryAdd(day.DayKey, day))
                throw new ArgumentException("Danh sách ngày mở cửa trong tuần bị trùng hoặc không hợp lệ.");
            if (!day.IsOpen) continue;
            var mOpen = ParseClock(day.MorningOpen, "Giờ mở cửa ca sáng");
            var mClose = ParseClock(day.MorningClose, "Giờ đóng cửa ca sáng");
            if (mOpen >= mClose)
                throw new ArgumentException($"Giờ mở cửa ca sáng phải trước giờ đóng cửa ({day.DayKey}).");
            if (day.HasAfternoon)
            {
                var aOpen = ParseClock(day.AfternoonOpen, "Giờ mở cửa ca chiều");
                var aClose = ParseClock(day.AfternoonClose, "Giờ đóng cửa ca chiều");
                if (aOpen < mClose)
                    throw new ArgumentException($"Giờ mở cửa ca chiều không được sớm hơn giờ đóng cửa ca sáng ({day.DayKey}).");
                if (aOpen >= aClose)
                    throw new ArgumentException($"Giờ mở cửa ca chiều phải trước giờ đóng cửa ca chiều ({day.DayKey}).");
            }
        }
        if (byDay.Count != OrderedDayKeys.Length)
            throw new ArgumentException("Thiếu cấu hình cho một số ngày trong tuần.");

        return await UpdateConfigurationAsync("CAU_HINH_GIO_MO_CUA", "ThoiGianMoCua", actor.AccountId, update.Revision, root =>
        {
            var previousOpening = root["ThoiGianMoCua"]?.DeepClone();
            var borrowObj = root["Muon"]?.AsObject() ?? new JsonObject();
            root["Muon"] = borrowObj;
            var previousStop = borrowObj["SoPhutNgungTruocDongCua"]?.GetValue<int>() ?? 15;
            borrowObj["SoPhutNgungTruocDongCua"] = update.StopBorrowMinutesBeforeClose;

            var openingObj = new JsonObject();
            foreach (var key in OrderedDayKeys)
                openingObj[key] = BuildDayArray(byDay[key]);
            // Keep legacy ThuHaiDenThuSau synchronized with Monday for compatibility.
            openingObj["ThuHaiDenThuSau"] = BuildDayArray(byDay["ThuHai"]);
            root["ThoiGianMoCua"] = openingObj;

            return JsonSerializer.Serialize(new
            {
                Before = new { OpeningHours = previousOpening, StopMinutes = previousStop },
                After = new { OpeningHours = openingObj, StopMinutes = update.StopBorrowMinutesBeforeClose }
            });
        }, ct);
    }

    private static TimeSpan ParseClock(string? value, string label)
    {
        if (!TimeSpan.TryParseExact(value?.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out var parsed)
            || parsed < TimeSpan.Zero || parsed >= TimeSpan.FromDays(1))
            throw new ArgumentException($"{label} phải đúng định dạng HH:mm (ví dụ 07:30).");
        return parsed;
    }

    private static JsonArray BuildDayArray(OpeningHoursDayUpdate day)
    {
        var arr = new JsonArray();
        if (!day.IsOpen) return arr;
        arr.Add(new JsonArray(JsonValue.Create(day.MorningOpen.Trim()), JsonValue.Create(day.MorningClose.Trim())));
        if (day.HasAfternoon)
            arr.Add(new JsonArray(JsonValue.Create(day.AfternoonOpen.Trim()), JsonValue.Create(day.AfternoonClose.Trim())));
        return arr;
    }

    private async Task<SystemConfigurationInfo> UpdateConfigurationAsync(
        string action,
        string recordKey,
        int actorId,
        string expectedRevision,
        Func<JsonObject, string> mutateAndBuildAuditJson,
        CancellationToken ct)
    {
        await CalendarLock.WaitAsync(ct);
        string? temporary = null;
        try
        {
            var path = ConfigurationPath;
            var before = await BusinessConfigurationFile.ReadAsync(ct);
            if (string.IsNullOrEmpty(expectedRevision) || expectedRevision != Revision(before))
                throw new InvalidOperationException("Cấu hình đã thay đổi hoặc máy chủ chưa hỗ trợ lưu cấu hình. Tải lại cấu hình trước khi lưu.");
            var root = JsonNode.Parse(before)!.AsObject();
            var auditDetails = mutateAndBuildAuditJson(root);
            var after = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllTextAsync(temporary, after, new UTF8Encoding(false), ct);

            // Keep a failed database/audit operation from publishing a configuration change.
            await using var connection = await connectionFactory.OpenAsync(ct);
            await using var tx = await connection.BeginTransactionAsync(ct);
            using var command = connection.CreateCommand();
            command.Transaction = tx;
            command.CommandText = "INSERT INTO NhatKy(IdTaiKhoan,HanhDong,BangDuLieu,KhoaBanGhi,ChiTiet) VALUES(@actor,@action,'CauHinh',@key,@details)";
            command.Parameters.AddWithValue("@actor", actorId);
            command.Parameters.AddWithValue("@action", action);
            command.Parameters.AddWithValue("@key", recordKey);
            command.Parameters.AddWithValue("@details", auditDetails);
            await command.ExecuteNonQueryAsync(ct);
            // Rename within the same directory: readers see a complete old or new document.
            File.Move(temporary, path, true);
            temporary = null;
            try { await tx.CommitAsync(CancellationToken.None); }
            catch
            {
                temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                await File.WriteAllTextAsync(temporary, before, new UTF8Encoding(false));
                File.Move(temporary, path, true);
                temporary = null;
                throw;
            }
            return DescribeConfiguration(after);
        }
        finally
        {
            try { if (temporary is not null && File.Exists(temporary)) File.Delete(temporary); }
            finally { CalendarLock.Release(); }
        }
    }

    public async Task<IReadOnlyList<AuditLogEntry>> GetAuditLogAsync(
        string sessionId, DateTime from, DateTime to, CancellationToken cancellationToken)
    {
        await RequireAuditor(sessionId,cancellationToken);
        if (from >= to)
        {
            throw new ArgumentException("Ngày bắt đầu phải trước ngày kết thúc.");
        }
        if (to - from > TimeSpan.FromDays(366))
        {
            throw new ArgumentException("Mỗi lần tra cứu nhật ký tối đa 366 ngày.");
        }

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT n.IdNhatKy, n.ThoiDiem, n.IdTaiKhoan, a.TenDangNhap,
                   n.HanhDong, n.BangDuLieu, n.KhoaBanGhi, CAST(n.ChiTiet AS CHAR)
            FROM NhatKy n
            LEFT JOIN TaiKhoan a ON a.IdTaiKhoan=n.IdTaiKhoan
            WHERE n.ThoiDiem>=@from AND n.ThoiDiem<@to
            ORDER BY n.IdNhatKy ASC
            LIMIT 500";
        command.Parameters.AddWithValue("@from", from);
        command.Parameters.AddWithValue("@to", to);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var entries = new List<AuditLogEntry>();
        while (await reader.ReadAsync(cancellationToken))
        {
            entries.Add(new AuditLogEntry(
                reader.GetInt64(0), reader.GetDateTime(1),
                reader.IsDBNull(2) ? null : reader.GetInt32(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetString(4), reader.GetString(5), reader.GetString(6), reader.GetString(7)));
        }
        return entries;
    }

    private async Task<SessionInfo> RequireStaff(string sessionId,CancellationToken cancellationToken)
    {
        var session=await authentication.ValidateSessionAsync(sessionId,cancellationToken);
        if (session.Role is not ("QUAN_TRI" or "QUAN_LY_THU_VIEN" or "BIEN_MUC" or "THU_THU"))
        {
            throw new UnauthorizedAccessException("Cần đăng nhập bằng tài khoản nhân viên.");
        }
        return session;
    }

    private async Task<SessionInfo> RequireAuditor(string sessionId,CancellationToken cancellationToken)
    {
        var session=await authentication.ValidateSessionAsync(sessionId,cancellationToken);
        if (session.Role is not ("QUAN_TRI" or "QUAN_LY_THU_VIEN"))
        {
            throw new UnauthorizedAccessException("Chỉ Quản trị hoặc Quản lý thư viện được tra cứu nhật ký.");
        }
        return session;
    }
}
