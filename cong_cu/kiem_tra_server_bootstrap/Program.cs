using MySql.Data.MySqlClient;
using ThuVienDAU.Configuration;
using ThuVienDAU.Data;
using ThuVienDAU.Models;
using ThuVienDAU.Server.Services;
using ThuVienDAU.Server.Controllers;
using ThuVienDAU.Protocol;
using System.Text.Json;

if (args.Length != 1 || !uint.TryParse(args[0], out var port) || port is 0 or > 65535)
    throw new ArgumentException("Cần cổng mysqld fixture riêng. Chạy bằng integration.py, không dùng MySQL thật.");
var count = 0;
var fixture = "BootstrapFixture_" + Guid.NewGuid().ToString("N");
DatabaseOptions Options(string name, string user = "root", string password = "") => new()
    { Server = "127.0.0.1", Port = port, Database = name, User = user, Password = password, SslMode = "Disabled" };
var options = Options(fixture);
var bootstrap = new DatabaseBootstrapper();
void Check(bool ok, string label) { if (!ok) throw new Exception(label); count++; Console.WriteLine("PASS " + label); }
async Task<object?> Sql(string sql)
{
    var builder = new MySqlConnectionStringBuilder(options.BuildConnectionString()) { Database = "", Pooling = false };
    await using var db = new MySqlConnection(builder.ConnectionString); await db.OpenAsync();
    using var cmd = new MySqlCommand(sql, db); return await cmd.ExecuteScalarAsync();
}
async Task Reject(Func<Task> action, string fragment, string label)
{
    try { await action(); throw new Exception("Expected rejection: " + label); }
    catch (InvalidOperationException ex)
    {
        if (!ex.Message.Contains(fragment, StringComparison.Ordinal))
            throw new Exception(label + ": " + ex.Message + " (mã " + (ex.InnerException as MySqlException)?.Number + ")");
        Check(true, label);
    }
}
var logs = new List<string>();
Check(await bootstrap.EnsureCreatedAsync(options, logs.Add), "new configured database created from embedded canonical SQL");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA='{fixture}' AND TABLE_TYPE='BASE TABLE'")) == 20, "20 tables created");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA='{fixture}' AND TABLE_NAME NOT LIKE 'vw_%'")) == 160, "160 table columns created");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{fixture}`.Khoa")) == 9 && Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{fixture}`.NganhDaoTao")) == 18, "faculty and training-major seed data initialized");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{fixture}`.MucPhanLoaiDDC")) == 40, "DDC reference seeds initialized");
Check(Convert.ToInt32(await Sql("SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME='ThuVienDAU'")) == 0, "configured name does not create hard-coded ThuVienDAU schema");

await Sql($"INSERT INTO `{fixture}`.ViTriLuuTru(DayKe,Ngan) VALUES('FIXTURE','KEEP')");
Check(!await bootstrap.EnsureCreatedAsync(options, logs.Add), "existing compatible database reused");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{fixture}`.ViTriLuuTru WHERE DayKe='FIXTURE' AND Ngan='KEEP'")) == 1, "existing data preserved on restart");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{fixture}`.Khoa")) == 9, "restart does not duplicate seeds");

await Reject(() => bootstrap.EnsureInitialAdministratorAsync(options, null, null), "chưa có tài khoản", "missing first-admin credentials rejected without default password");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{fixture}`.TaiKhoan")) == 0, "missing credentials do not create any account");
const string initialPassword = "FixtureAdmin!2026";
await bootstrap.EnsureInitialAdministratorAsync(options, "fixture-admin", initialPassword);
var session = await new AuthenticationService(options).LoginAsync(new LoginRequest("fixture-admin", initialPassword), CancellationToken.None);
Check(session.Role == "QUAN_TRI", "new administrator authenticates through existing PBKDF2 login");
await bootstrap.EnsureInitialAdministratorAsync(options, "changed", "short");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{fixture}`.TaiKhoan")) == 1, "existing accounts not replaced or supplemented by setup");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{fixture}`.NhatKy WHERE HanhDong='KHOI_TAO_QUAN_TRI'")) == 1, "first-admin creation audit written exactly once");
Check(Convert.ToInt32(await Sql($"SELECT ABS(TIMESTAMPDIFF(SECOND, UTC_TIMESTAMP()+INTERVAL 7 HOUR,ThoiDiem)) FROM `{fixture}`.NhatKy WHERE HanhDong='KHOI_TAO_QUAN_TRI'")) < 10, "initial-admin audit uses library timezone UTC+7");
Check(!string.Join('\n', logs).Contains(initialPassword, StringComparison.Ordinal), "initialization logs contain no password");

var simultaneous = Options(fixture + "Concurrent");
async Task<bool> InitializeWithLockRetry(DatabaseOptions configuration)
{
    // The disposable MySQL fixture may need longer than one lock wait timeout for DDL on a busy disk.
    // Retry only the known advisory-lock contention; all other failures remain test failures.
    for (var attempt = 0; ; attempt++)
    {
        try { return await bootstrap.EnsureCreatedAsync(configuration, _ => { }); }
        catch (InvalidOperationException ex) when (attempt < 2 && ex.Message ==
            "Một tiến trình khác đang khởi tạo CSDL. Chờ tiến trình đó hoàn tất rồi thử lại.")
        { await Task.Delay(150); }
    }
}
var concurrentResults = await Task.WhenAll(InitializeWithLockRetry(simultaneous), InitializeWithLockRetry(simultaneous));
Check(concurrentResults.Count(x => x) == 1, "concurrent initializers serialize and seed only once");
var adminConcurrent = await Task.WhenAll(TryAdmin("first"), TryAdmin("second"));
async Task<bool> TryAdmin(string username) { await bootstrap.EnsureInitialAdministratorAsync(simultaneous, username, initialPassword); return true; }
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{simultaneous.Database}`.TaiKhoan")) == 1, "concurrent admin setup creates only one account");

var empty = Options(fixture + "Empty"); await Sql($"CREATE DATABASE `{empty.Database}`");
Check(await bootstrap.EnsureCreatedAsync(empty, _ => { }), "pre-created empty schema initialized safely");
var partial = Options(fixture + "Partial"); await Sql($"CREATE DATABASE `{partial.Database}`; CREATE TABLE `{partial.Database}`.KeepMe(Id INT)");
await Reject(() => bootstrap.EnsureCreatedAsync(partial, _ => { }), "không phù hợp", "incomplete or unrelated schema rejected");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA='{partial.Database}'")) == 1, "incompatible schema neither deleted nor modified");

await Sql($"UPDATE `{fixture}`.Khoa SET TenKhoa='User-edited fixture faculty' WHERE MaKhoa='KHOA_CNTT'");
var originalHash = Convert.ToString(await Sql($"SELECT HEX(MatKhauDaBam) FROM `{fixture}`.TaiKhoan WHERE TenDangNhap='fixture-admin'"));
var originalAccountCount = Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{fixture}`.TaiKhoan"));
var originalAuditCount = Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{fixture}`.NhatKy"));
await Sql($"DROP PROCEDURE `{fixture}`.DoiTrangThaiDangNhapDocGia");
Check(!await bootstrap.EnsureCreatedAsync(options, logs.Add), "legacy schema gets only missing reader-login procedure without recreating database");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA='{fixture}' AND ROUTINE_NAME='DoiTrangThaiDangNhapDocGia'")) == 1, "reader-login procedure added in configured schema");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{fixture}`.ViTriLuuTru WHERE DayKe='FIXTURE' AND Ngan='KEEP'")) == 1 &&
    Convert.ToString(await Sql($"SELECT TenKhoa FROM `{fixture}`.Khoa WHERE MaKhoa='KHOA_CNTT'")) == "User-edited fixture faculty", "legacy addition preserves user records and modified seed data");
Check(Convert.ToString(await Sql($"SELECT HEX(MatKhauDaBam) FROM `{fixture}`.TaiKhoan WHERE TenDangNhap='fixture-admin'")) == originalHash &&
    Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{fixture}`.TaiKhoan")) == originalAccountCount &&
    Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{fixture}`.NhatKy")) == originalAuditCount, "legacy addition preserves account hash and audit data");
try { await Sql($"CALL `{fixture}`.DoiTrangThaiDangNhapDocGia(999999,1,0,'Fixture wrong role')"); throw new Exception("Expected role rejection"); }
catch (MySqlException ex) { Check(ex.Message.Contains("Chi Quan tri duoc khoa/mo dang nhap doc gia.", StringComparison.Ordinal), "added procedure retains admin-only reader login permission"); }
await Sql($"ALTER PROCEDURE `{fixture}`.DoiTrangThaiDangNhapDocGia COMMENT 'Keep existing procedure metadata'");
Check(!await bootstrap.EnsureCreatedAsync(options, logs.Add), "legacy addition retry succeeds without duplicate creation");
Check(Convert.ToString(await Sql($"SELECT ROUTINE_COMMENT FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA='{fixture}' AND ROUTINE_NAME='DoiTrangThaiDangNhapDocGia'")) == "Keep existing procedure metadata", "existing procedure is never replaced");

// Older schemas did not include the cataloguer role, despite exposing it in the UI.
await bootstrap.EnsureInitialAdministratorAsync(empty, "legacy-admin", initialPassword);
var legacyAuth = new AuthenticationService(empty);
var legacyAdmin = await legacyAuth.LoginAsync(new LoginRequest("legacy-admin", initialPassword), CancellationToken.None);
var legacyController = new AuthenticationController(legacyAuth);
await Sql($"ALTER TABLE `{empty.Database}`.TaiKhoan DROP CHECK RB_TaiKhoan_2, ADD CONSTRAINT RB_TaiKhoan_2 CHECK (VaiTro IN ('QUAN_TRI','QUAN_LY_THU_VIEN','THU_THU','DOC_GIA'))");
var legacyRequest = new ProvisionAccountRequest(legacyAdmin.SessionId, "fixture-cataloguer", initialPassword, "BIEN_MUC", null);
var rejectedAccount = await legacyController.HandleAsync(new TcpRequest(1, Guid.NewGuid().ToString("N"), "AUTH_PROVISION", JsonSerializer.SerializeToElement(legacyRequest), legacyAdmin.SessionId), CancellationToken.None);
Check(!rejectedAccount.Success && rejectedAccount.ErrorNumber == 3819 && !rejectedAccount.Error!.Contains("Không truy cập được MySQL"), "legacy role check is reproduced with an accurate validation error");
var oldAuditCount = Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{empty.Database}`.NhatKy"));
Check(!await bootstrap.EnsureCreatedAsync(empty, logs.Add), "legacy account role check upgraded without recreating database");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{empty.Database}`.TaiKhoan")) == 1 && Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{empty.Database}`.NhatKy")) == oldAuditCount, "role upgrade preserves accounts and audit records");
foreach (var role in new[] { "BIEN_MUC", "THU_THU", "QUAN_LY_THU_VIEN" })
{
    var username = "fixture-" + role;
    var id = await legacyAuth.ProvisionAccountAsync(new ProvisionAccountRequest(legacyAdmin.SessionId, username, initialPassword, role, null), CancellationToken.None);
    Check(id > 0 && (await legacyAuth.LoginAsync(new LoginRequest(username, initialPassword), CancellationToken.None)).Role == role, "provision and login succeed for " + role);
}
Check(!await bootstrap.EnsureCreatedAsync(empty, logs.Add), "role upgrade is safe to repeat");
await ImportAccountChecks.Run(empty, legacyAuth, initialPassword, Check);
await Sql($"ALTER TABLE `{empty.Database}`.TaiKhoan DROP CHECK RB_TaiKhoan_2, ADD CONSTRAINT RB_TaiKhoan_2 CHECK (VaiTro IN ('QUAN_TRI','QUAN_LY_THU_VIEN','BIEN_MUC','THU_THU','DOC_GIA') AND TenDangNhap<>'BLOCKED')");
await Reject(() => bootstrap.EnsureCreatedAsync(empty, _ => { }), "ràng buộc vai trò", "unknown custom role constraint is not overwritten");
await Sql($"ALTER TABLE `{empty.Database}`.TaiKhoan DROP CHECK RB_TaiKhoan_2, ADD CONSTRAINT RB_TaiKhoan_2 CHECK (VaiTro IN ('QUAN_TRI','QUAN_LY_THU_VIEN','BIEN_MUC','THU_THU','DOC_GIA'))");

await Sql($"""
    DROP TRIGGER `{empty.Database}`.DocGia_KiemTraThem;
    DROP TRIGGER `{empty.Database}`.DocGia_KiemTraSua;
    CREATE TRIGGER `{empty.Database}`.DocGia_KiemTraThem BEFORE INSERT ON `{empty.Database}`.DocGia FOR EACH ROW BEGIN IF NEW.DuocMuon=0 THEN CALL `{empty.Database}`.KiemTraQuanLy(NEW.IdNguoiDoiQuyen); END IF; END;
    CREATE TRIGGER `{empty.Database}`.DocGia_KiemTraSua BEFORE UPDATE ON `{empty.Database}`.DocGia FOR EACH ROW BEGIN IF NEW.DuocMuon<>OLD.DuocMuon OR NOT(NEW.KhoaDen <=> OLD.KhoaDen) OR NOT(NEW.LyDoKhoa <=> OLD.LyDoKhoa) THEN CALL `{empty.Database}`.KiemTraQuanLy(NEW.IdNguoiDoiQuyen); END IF; END;
    """);
Check(!await bootstrap.EnsureCreatedAsync(empty, logs.Add), "legacy DocGia borrow triggers upgraded safely without recreating database");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA='{empty.Database}' AND TRIGGER_NAME IN ('DocGia_KiemTraThem','DocGia_KiemTraSua') AND ACTION_STATEMENT LIKE '%THU_THU%'")) == 2, "upgraded DocGia triggers restrict borrow lock to THU_THU");

// A missing later-validated object must prevent the known procedure addition too.
await Sql($"DROP PROCEDURE `{empty.Database}`.DoiTrangThaiDangNhapDocGia; DROP VIEW `{empty.Database}`.vw_NganhTheoKhoa");
await Reject(() => bootstrap.EnsureCreatedAsync(empty, _ => { }), "VIEWS", "legacy addition validates remaining schema before any DDL");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA='{empty.Database}' AND ROUTINE_NAME='DoiTrangThaiDangNhapDocGia'")) == 0, "incompatible legacy schema receives no procedure writes");

await Sql($"DROP PROCEDURE `{simultaneous.Database}`.DoiTrangThaiDangNhapDocGia; CREATE USER 'bootstrap_legacy_readonly'@'127.0.0.1' IDENTIFIED WITH mysql_native_password BY 'FixtureLegacy!2026'; GRANT SELECT,SHOW VIEW,TRIGGER,EXECUTE ON `{simultaneous.Database}`.* TO 'bootstrap_legacy_readonly'@'127.0.0.1'");
await Reject(() => bootstrap.EnsureCreatedAsync(Options(simultaneous.Database, "bootstrap_legacy_readonly", "FixtureLegacy!2026"), _ => { }), "quyền", "missing CREATE ROUTINE privilege gets actionable error without data changes");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA='{simultaneous.Database}' AND ROUTINE_NAME='DoiTrangThaiDangNhapDocGia'")) == 0, "failed procedure addition leaves schema intact for retry");
Check(!await bootstrap.EnsureCreatedAsync(simultaneous, _ => { }), "procedure addition can retry with sufficient privileges");

await Sql($"DROP PROCEDURE `{fixture}`.DoiTrangThaiDangNhapDocGia");
await Sql($"DROP PROCEDURE `{fixture}`.KiemTraQuanLy");
await Reject(() => bootstrap.EnsureCreatedAsync(options, _ => { }), "ROUTINES", "missing routine rejected instead of accepting table-only schema");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{fixture}`.ViTriLuuTru")) == 1, "validation failure preserves existing records");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA='{fixture}' AND ROUTINE_NAME='DoiTrangThaiDangNhapDocGia'")) == 0, "missing another routine prevents legacy addition");

using (var cancel = new CancellationTokenSource())
{
    cancel.Cancel();
    try { await bootstrap.EnsureCreatedAsync(Options(fixture + "Cancelled"), _ => { }, cancel.Token); throw new Exception("Expected cancellation"); }
    catch (OperationCanceledException) { Check(true, "cancellation before connection honored"); }
}
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME='{fixture}Cancelled'")) == 0, "pre-cancelled initialization creates no database");
var interrupted = Options(fixture + "Interrupted");
using (var cancel = new CancellationTokenSource())
{
    try
    {
        await bootstrap.EnsureCreatedAsync(interrupted, message => { if (message.Contains("25/", StringComparison.Ordinal)) cancel.Cancel(); }, cancel.Token);
        throw new Exception("Expected DDL cancellation");
    }
    catch (OperationCanceledException) { Check(true, "cancellation during DDL stops initialization"); }
}
await Sql($"INSERT INTO `{interrupted.Database}`.Khoa(MaKhoa,TenKhoa) VALUES('KEPT','Fixture kept after cancellation')");
await Reject(() => bootstrap.EnsureCreatedAsync(interrupted, _ => { }), "không phù hợp", "retry of interrupted schema fails instead of rerunning DDL");
Check(Convert.ToInt32(await Sql($"SELECT COUNT(*) FROM `{interrupted.Database}`.Khoa WHERE MaKhoa='KEPT'")) == 1, "retry preserves data in partially initialized schema");
await Sql("CREATE USER 'bootstrap_limited'@'127.0.0.1' IDENTIFIED WITH mysql_native_password BY 'FixtureLimited!2026'");
await Reject(() => bootstrap.EnsureCreatedAsync(Options(fixture + "Denied", "bootstrap_limited", "FixtureLimited!2026"), _ => { }), "quyền", "insufficient CREATE privilege gets actionable error");
await Reject(() => bootstrap.EnsureCreatedAsync(Options(fixture + "BadPassword", "bootstrap_limited", "wrong"), _ => { }), "đăng nhập", "wrong MySQL password gets safe login error");
try { await bootstrap.EnsureCreatedAsync(Options("unsafe;DROP"), _ => { }); throw new Exception("Expected invalid name"); }
catch (ArgumentException) { Check(true, "unsafe database name rejected before SQL"); }
Console.WriteLine($"PASS {count} bootstrap checks (isolated mysqld only)");
