namespace ThuVienDAU.Models;

public sealed record SystemConfigurationInfo(string Json, IReadOnlyList<string> PendingDecisions, string Revision = "");

public sealed record HolidayCalendarUpdate(string[] Dates, bool Confirmed, string Revision);

public sealed record OpeningHoursDayUpdate(
    string DayKey,
    bool IsOpen,
    string MorningOpen,
    string MorningClose,
    bool HasAfternoon,
    string AfternoonOpen,
    string AfternoonClose);

public sealed record OpeningHoursUpdate(
    OpeningHoursDayUpdate[] Days,
    int StopBorrowMinutesBeforeClose,
    string Revision);

public sealed record BorrowRulesUpdate(
    int StudentMaxBooks,
    int StudentLoanDays,
    int StudentDailyFine,
    int StaffMaxBooks,
    int StaffLoanDays,
    int StaffDailyFine,
    int StudyDefaultMonths,
    int StudyMaxMonths,
    int RenewMaxNormalDays,
    int RenewMaxStudyMonths,
    bool RequireNoOtherRequest,
    int MinSuspensionDays,
    int MaxSuspensionDays,
    int LostBookPriceMultiplier,
    int ReplacementTechFee,
    string Revision);

public sealed record AuditLogEntry(
    long LogId,
    DateTime Timestamp,
    int? AccountId,
    string? Username,
    string Action,
    string TableName,
    string RecordKey,
    string DetailsJson);
