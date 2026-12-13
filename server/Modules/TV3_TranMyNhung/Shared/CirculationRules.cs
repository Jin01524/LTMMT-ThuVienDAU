using System.Text.Json;

namespace ThuVienDAU.Circulation;

public sealed class CirculationRules
{
    public Dictionary<DayOfWeek, (TimeSpan Start, TimeSpan End)[]> OpeningHours { get; } = new();
    public HashSet<DateOnly> Holidays { get; } = new();
    public bool CalendarConfirmed { get; set; }
    public int StopMinutes { get; private set; }
    public int StudentMaxBooks { get; private set; } = 2;
    public int StandardStudentDays { get; private set; } = 10;
    public decimal StudentDailyFine { get; private set; } = 2000m;
    public int StaffMaxBooks { get; private set; } = 3;
    public int StandardStaffDays { get; private set; } = 15;
    public decimal StaffDailyFine { get; private set; } = 0m;
    public int StudyDefaultMonths { get; private set; } = 4;
    public int StudyMaxMonths { get; private set; } = 5;
    public int RenewMaxNormalDays { get; private set; } = 10;
    public int RenewMaxStudyMonths { get; private set; } = 5;
    public bool RequireNoOtherRequest { get; private set; } = true;
    public int MinSuspensionDays { get; private set; } = 7;
    public int MaxSuspensionDays { get; private set; } = 28;
    public decimal LostBookPriceMultiplier { get; private set; } = 2m;
    public decimal ReplacementTechFee { get; private set; } = 20000m;
    public static CirculationRules Load()
    {
        using var doc = JsonDocument.Parse(ThuVienDAU.Configuration.BusinessConfigurationFile.Read());
        var root = doc.RootElement;
        var borrow = root.GetProperty("Muon");
        var hasSv = borrow.TryGetProperty("SinhVien", out var sv);
        var hasCb = borrow.TryGetProperty("CanBoGiangVien", out var cb);
        var hasStudy = borrow.TryGetProperty("HocTapNghienCuu", out var study);
        var hasRenew = root.TryGetProperty("GiaHan", out var renew);
        var hasSuspend = root.TryGetProperty("DinhChiSinhVien", out var suspend);
        var hasComp = root.TryGetProperty("BoiThuong", out var comp);
        var rules = new CirculationRules
        {
            StopMinutes = borrow.GetProperty("SoPhutNgungTruocDongCua").GetInt32(),
            CalendarConfirmed = root.GetProperty("DaXacNhanLichMienPhat").GetBoolean(),
            StudentMaxBooks = hasSv && sv.TryGetProperty("SoDauSachToiDa", out var svMax) ? svMax.GetInt32() : 2,
            StandardStudentDays = hasSv && sv.TryGetProperty("SoNgayMuon", out var svDays) ? svDays.GetInt32() : 10,
            StudentDailyFine = hasSv && sv.TryGetProperty("MucPhatNgay", out var svFine) ? svFine.GetDecimal() : 2000m,
            StaffMaxBooks = hasCb && cb.TryGetProperty("SoDauSachToiDa", out var cbMax) ? cbMax.GetInt32() : 3,
            StandardStaffDays = hasCb && cb.TryGetProperty("SoNgayMuon", out var cbDays) ? cbDays.GetInt32() : 15,
            StaffDailyFine = hasCb && cb.TryGetProperty("MucPhatNgay", out var cbFine) ? cbFine.GetDecimal() : 0m,
            StudyDefaultMonths = hasStudy && study.TryGetProperty("ThoiHanMacDinhThang", out var defM) ? defM.GetInt32() : 4,
            StudyMaxMonths = hasStudy && study.TryGetProperty("ThoiHanToiDaThang", out var maxM) ? maxM.GetInt32() : 5,
            RenewMaxNormalDays = hasRenew && renew.TryGetProperty("ToiDaNgayMuonThuong", out var rDays) ? rDays.GetInt32() : 10,
            RenewMaxStudyMonths = hasRenew && renew.TryGetProperty("ToiDaThangMuonHoc", out var rMonths) ? rMonths.GetInt32() : 5,
            RequireNoOtherRequest = !hasRenew || !renew.TryGetProperty("XacNhanKhongCoNguoiKhacDangKy", out var reqNo) || reqNo.GetBoolean(),
            MinSuspensionDays = hasSuspend && suspend.TryGetProperty("SoNgayToiThieu", out var sMin) ? sMin.GetInt32() : 7,
            MaxSuspensionDays = hasSuspend && suspend.TryGetProperty("SoNgayToiDa", out var sMax) ? sMax.GetInt32() : 28,
            LostBookPriceMultiplier = hasComp && comp.TryGetProperty("HeSoGiaBia", out var mul) ? mul.GetDecimal() : 2m,
            ReplacementTechFee = hasComp && comp.TryGetProperty("PhiKyThuatDenSach", out var fee) ? fee.GetDecimal() : 20000m
        };
        var opening = root.GetProperty("ThoiGianMoCua");
        foreach (DayOfWeek day in Enum.GetValues<DayOfWeek>())
        {
            string dayKey = DayConfigKey(day);
            string fallbackKey = day == DayOfWeek.Sunday ? "ChuNhat" : day == DayOfWeek.Saturday ? "ThuBay" : "ThuHaiDenThuSau";
            var slotArray = opening.TryGetProperty(dayKey, out var exact) ? exact : opening.GetProperty(fallbackKey);
            rules.OpeningHours[day] = slotArray.EnumerateArray().Select(x => (TimeSpan.Parse(x[0].GetString()!), TimeSpan.Parse(x[1].GetString()!))).ToArray();
        }
        foreach (var date in root.GetProperty("NgayLeTetMienPhat").EnumerateArray()) rules.Holidays.Add(DateOnly.ParseExact(date.GetString()!, "yyyy-MM-dd"));
        return rules;
    }
    private static string DayConfigKey(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "ThuHai",
        DayOfWeek.Tuesday => "ThuBa",
        DayOfWeek.Wednesday => "ThuTu",
        DayOfWeek.Thursday => "ThuNam",
        DayOfWeek.Friday => "ThuSau",
        DayOfWeek.Saturday => "ThuBay",
        _ => "ChuNhat"
    };
    private static string DayDisplay(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Thứ Hai",
        DayOfWeek.Tuesday => "Thứ Ba",
        DayOfWeek.Wednesday => "Thứ Tư",
        DayOfWeek.Thursday => "Thứ Năm",
        DayOfWeek.Friday => "Thứ Sáu",
        DayOfWeek.Saturday => "Thứ Bảy",
        _ => "Chủ Nhật"
    };
    public void RequireOpen(DateTime now, bool borrowing)
    {
        if (CalendarConfirmed && Holidays.Contains(DateOnly.FromDateTime(now))) throw new InvalidOperationException("Thư viện nghỉ lễ/Tết vào ngày này.");
        if (!OpeningHours.TryGetValue(now.DayOfWeek, out var windows)) throw new InvalidOperationException("Thiếu lịch mở cửa.");
        foreach (var (start, end) in windows)
        {
            if (now.TimeOfDay < start || now.TimeOfDay >= end) continue;
            if (borrowing && now.TimeOfDay >= end - TimeSpan.FromMinutes(StopMinutes))
                throw new InvalidOperationException($"Ngừng tiếp nhận mượn trong {StopMinutes} phút cuối buổi (đóng cửa {end:hh\\:mm}).");
            return;
        }
        if (windows.Length == 0)
            throw new InvalidOperationException($"Ngoài giờ mở cửa ({DayDisplay(now.DayOfWeek)}: đóng cửa).");
        var summary = string.Join(", ", windows.Select(w => $"{w.Start:hh\\:mm}–{w.End:hh\\:mm}"));
        throw new InvalidOperationException($"Ngoài giờ mở cửa hôm nay ({DayDisplay(now.DayOfWeek)}: {summary}).");
    }
    public (int Raw, int Excluded, int Net) Overdue(DateTime due, DateTime end)
    {
        if (end <= due) return (0, 0, 0);
        // A due date is the end of its calendar day; each subsequent started day is one overdue day.
        int raw = Math.Max(1, (end.Date - due.Date).Days);
        int excluded = Enumerable.Range(1, raw).Count(i => Holidays.Contains(DateOnly.FromDateTime(due.Date.AddDays(i))));
        return (raw, excluded, raw - excluded);
    }
    public static DateTime EndOfDay(DateTime date) => date.Date.AddDays(1).AddSeconds(-1);
}
