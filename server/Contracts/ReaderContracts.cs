namespace ThuVienDAU.Models;

public sealed record ReaderProfile(
    int ReaderId,
    string SchoolId,
    string Name,
    string ReaderType,
    string? Faculty,
    string? Major,
    string ProfileStatus,
    bool CanBorrow,
    DateTime? BorrowBlockedUntil,
    string? BorrowBlockReason,
    int ActiveLoans,
    int UnresolvedFines);

public sealed record ReaderSearchResult(IReadOnlyList<ReaderProfile> Readers);

public sealed record BorrowPermissionRequest(
    string SessionId,
    bool CanBorrow,
    string Reason,
    int? SuspensionDays = null);

public sealed record BorrowPermissionResult(
    int ReaderId,
    bool CanBorrow,
    DateTime? BorrowBlockedUntil,
    string? BorrowBlockReason,
    int ActiveLoans,
    int UnresolvedFines);

public sealed record ReaderFacultyOption(int FacultyId, string Code, string Name);

public sealed record ReaderMajorOption(string Code, int FacultyId, string Name);

public sealed record ReaderFormOptions(
    IReadOnlyList<ReaderFacultyOption> Faculties,
    IReadOnlyList<ReaderMajorOption> Majors,
    int MinSuspensionDays = 7,
    int MaxSuspensionDays = 28);

public sealed record ReaderUpdateRequest(
    string SessionId,
    int ReaderId,
    string Name,
    string ReaderType,
    int? FacultyId,
    string? MajorCode,
    string ProfileStatus,
    bool CanBorrow,
    string? Reason,
    int? SuspensionDays = null);
