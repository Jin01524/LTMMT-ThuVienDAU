using ThuVienDAU.Models;
namespace ThuVienDAU.Services;
public sealed class SystemAdministrationClientService(TcpCommandClient transport)
{
    private readonly FeatureCommandClient client = new(transport);
    public Task<SystemConfigurationInfo> GetConfigurationAsync(string sessionId, CancellationToken ct = default)
        => client.CallAsync<SystemConfigurationInfo>("TV1_CONFIGURATION", new { }, sessionId, ct);
    public Task<SystemConfigurationInfo> SaveHolidayCalendarAsync(string sessionId, HolidayCalendarUpdate calendar, CancellationToken ct = default)
        => client.CallAsync<SystemConfigurationInfo>("TV1_HOLIDAY_SAVE", calendar, sessionId, ct);
    public Task<SystemConfigurationInfo> SaveOpeningHoursAsync(string sessionId, OpeningHoursUpdate update, CancellationToken ct = default)
        => client.CallAsync<SystemConfigurationInfo>("TV1_OPENING_HOURS_SAVE", update, sessionId, ct);
    public Task<SystemConfigurationInfo> SaveBorrowRulesAsync(string sessionId, BorrowRulesUpdate update, CancellationToken ct = default)
        => client.CallAsync<SystemConfigurationInfo>("TV1_BORROW_RULES_SAVE", update, sessionId, ct);
    public async Task<IReadOnlyList<AuditLogEntry>> GetAuditLogAsync(string sessionId, DateTime from, DateTime to, CancellationToken ct = default)
        => await client.CallAsync<AuditLogEntry[]>("TV1_AUDIT", new AuditQuery(from, to), sessionId, ct);
}
