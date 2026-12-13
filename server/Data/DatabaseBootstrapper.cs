using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MySql.Data.MySqlClient;
using ThuVienDAU.Configuration;
using ThuVienDAU.Server.Services;

namespace ThuVienDAU.Data;

/// <summary>Creates a missing/empty schema and upgrades known legacy login structures while preserving existing data.</summary>
public sealed class DatabaseBootstrapper
{
    private const string ResourceName = "ThuVienDAU.Database.Schema.sql";
    private const string LegacyLoginProcedure = "DoiTrangThaiDangNhapDocGia";
    private static readonly Lazy<SchemaDefinition> Definition = new(ReadDefinition);

    public async Task<bool> EnsureCreatedAsync(DatabaseOptions options, Action<string> log, CancellationToken ct = default)
    {
        ValidateName(options.Database);
        var initializing = false;
        try
        {
            await using var db = await OpenControlConnectionAsync(options, ct);
            await CheckVersionAsync(db, ct);
            await AcquireLockAsync(db, options.Database, ct);
            try
            {
                using var exists = new MySqlCommand("SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME=@schema", db);
                exists.Parameters.AddWithValue("@schema", options.Database);
                var present = Convert.ToInt32(await exists.ExecuteScalarAsync(ct)) != 0;
                if (present && await HasObjectsAsync(db, options.Database, ct))
                {
                    log("CSDL đã tồn tại. Đang đối chiếu cấu trúc; không thay đổi dữ liệu.");
                    // Validate every other object first: a partially imported schema must not be
                    // mistaken for the older supported schema that only lacks this procedure.
                    var missingLoginProcedure = await ValidateSchemaAsync(db, options.Database, ct, allowLegacyLoginProcedure: true);
                    var legacyRoleCheck = await NeedsLegacyRoleUpgradeAsync(db, options.Database, ct);
                    if (legacyRoleCheck)
                    {
                        ct.ThrowIfCancellationRequested();
                        await db.ChangeDatabaseAsync(options.Database, ct);
                        using var upgrade = new MySqlCommand("ALTER TABLE TaiKhoan DROP CHECK RB_TaiKhoan_2, ADD CONSTRAINT RB_TaiKhoan_2 CHECK (VaiTro IN ('QUAN_TRI','QUAN_LY_THU_VIEN','BIEN_MUC','THU_THU','DOC_GIA'))", db) { CommandTimeout = 60 };
                        await upgrade.ExecuteNonQueryAsync(ct);
                        log("Đã bổ sung vai trò Biên mục vào ràng buộc tài khoản cũ. Giữ nguyên các tài khoản và dữ liệu.");
                    }
                    if (missingLoginProcedure)
                    {
                        ct.ThrowIfCancellationRequested();
                        var statement = Definition.Value.Statements.Single(s => Regex.IsMatch(s,
                            @"^\s*CREATE PROCEDURE " + LegacyLoginProcedure + @"\b", RegexOptions.IgnoreCase | RegexOptions.Multiline));
                        await db.ChangeDatabaseAsync(options.Database, ct);
                        log($"CSDL cũ thiếu duy nhất thủ tục {LegacyLoginProcedure}. Đang bổ sung; giữ nguyên dữ liệu và tài khoản.");
                        using var add = new MySqlCommand(statement, db) { CommandTimeout = 60 };
                        await add.ExecuteNonQueryAsync(ct);
                        await ValidateSchemaAsync(db, options.Database, ct);
                        log($"Đã bổ sung thủ tục {LegacyLoginProcedure} từ cấu trúc chuẩn của server.");
                    }
                    if (legacyRoleCheck) await ValidateSchemaAsync(db, options.Database, ct);
                    if (await NeedsLegacyBorrowTriggerUpgradeAsync(db, options.Database, ct))
                    {
                        ct.ThrowIfCancellationRequested();
                        await db.ChangeDatabaseAsync(options.Database, ct);
                        foreach (var triggerName in new[] { "DocGia_KiemTraThem", "DocGia_KiemTraSua" })
                        {
                            using (var drop = new MySqlCommand($"DROP TRIGGER IF EXISTS {triggerName}", db) { CommandTimeout = 60 })
                                await drop.ExecuteNonQueryAsync(ct);
                            var triggerSql = Definition.Value.Statements.Single(s => Regex.IsMatch(s,
                                @"^\s*CREATE TRIGGER " + triggerName + @"\b", RegexOptions.IgnoreCase | RegexOptions.Multiline));
                            using var createTrigger = new MySqlCommand(triggerSql, db) { CommandTimeout = 60 };
                            await createTrigger.ExecuteNonQueryAsync(ct);
                        }
                        await ValidateSchemaAsync(db, options.Database, ct);
                        log("Đã cập nhật quyền khóa/mở quyền mượn sang vai trò Thủ thư cho CSDL hiện có.");
                    }
                    log("Cấu trúc CSDL phù hợp. Giữ nguyên dữ liệu và các tài khoản hiện có.");
                    return false;
                }

                ct.ThrowIfCancellationRequested();
                if (!present)
                {
                    log("Đang tạo CSDL mới...");
                    using var create = new MySqlCommand($"CREATE DATABASE {Quote(options.Database)} CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci", db);
                    await create.ExecuteNonQueryAsync(ct);
                }
                else log("CSDL chưa có cấu trúc. Đang khởi tạo...");

                initializing = true;
                await db.ChangeDatabaseAsync(options.Database, ct);
                var statements = Definition.Value.Statements;
                for (var i = 0; i < statements.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    using var command = new MySqlCommand(statements[i], db) { CommandTimeout = 60 };
                    await command.ExecuteNonQueryAsync(ct);
                    if ((i + 1) % 25 == 0 || i + 1 == statements.Count)
                        log($"Khởi tạo cấu trúc và danh mục: {i + 1}/{statements.Count} bước.");
                }
                await ValidateSchemaAsync(db, options.Database, ct);
                log("Đã khởi tạo đầy đủ 20 bảng, ràng buộc, thủ tục, trigger, view và danh mục của hệ thống.");
                return true;
            }
            finally { await ReleaseLockAsync(db, options.Database); }
        }
        catch (OperationCanceledException)
        {
            if (initializing) log("Đã hủy khởi tạo. Các bước DDL đã chạy được giữ nguyên; cần kiểm tra cấu trúc trước khi chạy lại.");
            throw;
        }
        catch (MySqlException ex)
        {
            var message = ConnectionError(ex.Number);
            if (initializing) message += " Khởi tạo chưa hoàn tất; cấu trúc đã tạo được giữ nguyên. Hãy kiểm tra CSDL hoặc chọn tên CSDL mới để khởi tạo lại; chương trình không xóa dữ liệu.";
            throw new InvalidOperationException(message, ex);
        }
    }

    public async Task EnsureInitialAdministratorAsync(DatabaseOptions options, string? username, string? password, CancellationToken ct = default)
    {
        ValidateName(options.Database);
        try
        {
            await using var db = await OpenControlConnectionAsync(options, ct);
            await db.ChangeDatabaseAsync(options.Database, ct);
            using (var timezone = new MySqlCommand("SET SESSION time_zone='+07:00'", db))
                await timezone.ExecuteNonQueryAsync(ct);
            await AcquireLockAsync(db, options.Database, ct);
            try
            {
                await using var tx = await db.BeginTransactionAsync(ct);
                using var command = new MySqlCommand("SELECT IdTaiKhoan FROM TaiKhoan LIMIT 1 FOR UPDATE", db, tx);
                if (await command.ExecuteScalarAsync(ct) is not null)
                {
                    await tx.CommitAsync(ct);
                    return;
                }
                if (string.IsNullOrWhiteSpace(username) || username.Trim().Length > 100 ||
                    string.IsNullOrWhiteSpace(password) || password.Length is < 8 or > 256)
                    throw new InvalidOperationException("CSDL chưa có tài khoản. Điền tên và mật khẩu quản trị ban đầu (8–256 ký tự) trong cửa sổ khởi chạy rồi thử lại. Mật khẩu này khác mật khẩu MySQL.");

                command.CommandText = "INSERT INTO TaiKhoan(TenDangNhap,MatKhauDaBam,VaiTro,DangHoatDong) VALUES(@name,@hash,'QUAN_TRI',1)";
                command.Parameters.AddWithValue("@name", username.Trim());
                command.Parameters.AddWithValue("@hash", AuthenticationService.HashPassword(password));
                await command.ExecuteNonQueryAsync(ct);
                var id = command.LastInsertedId;
                command.Parameters.Clear();
                command.CommandText = "INSERT INTO NhatKy(IdTaiKhoan,HanhDong,BangDuLieu,KhoaBanGhi,ChiTiet) VALUES(@id,'KHOI_TAO_QUAN_TRI','TaiKhoan',@id,JSON_OBJECT('Nguon','Server launcher','VaiTro','QUAN_TRI'))";
                command.Parameters.AddWithValue("@id", id);
                await command.ExecuteNonQueryAsync(ct);
                await tx.CommitAsync(ct);
            }
            finally { await ReleaseLockAsync(db, options.Database); }
        }
        catch (MySqlException ex) { throw new InvalidOperationException(ConnectionError(ex.Number), ex); }
    }

    private static async Task<MySqlConnection> OpenControlConnectionAsync(DatabaseOptions options, CancellationToken ct)
    {
        var builder = new MySqlConnectionStringBuilder(options.BuildConnectionString())
        {
            Database = "", Pooling = false, AllowUserVariables = true, DefaultCommandTimeout = 60
        };
        var db = new MySqlConnection(builder.ConnectionString);
        try
        {
            await db.OpenAsync(ct);
            using var timezone = new MySqlCommand("SET SESSION time_zone='+07:00'", db);
            await timezone.ExecuteNonQueryAsync(ct);
            return db;
        }
        catch { await db.DisposeAsync(); throw; }
    }

    private static async Task CheckVersionAsync(MySqlConnection db, CancellationToken ct)
    {
        using var command = new MySqlCommand("SELECT VERSION()", db);
        var text = Convert.ToString(await command.ExecuteScalarAsync(ct)) ?? "";
        var match = Regex.Match(text, @"^(\d+)\.(\d+)\.(\d+)");
        if (text.Contains("MariaDB", StringComparison.OrdinalIgnoreCase) || !match.Success ||
            new Version(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), int.Parse(match.Groups[3].Value)) < new Version(8, 0, 21))
            throw new InvalidOperationException("Hệ thống cần MySQL Server 8.0.21 trở lên; schema này không dùng cho MariaDB.");
    }

    private static string LockName(string schema) => "ThuVienDAU.init." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(schema.ToUpperInvariant())))[..40];

    private static async Task AcquireLockAsync(MySqlConnection db, string schema, CancellationToken ct)
    {
        using var command = new MySqlCommand("SELECT GET_LOCK(@name,10)", db);
        command.Parameters.AddWithValue("@name", LockName(schema));
        if (Convert.ToInt32(await command.ExecuteScalarAsync(ct)) != 1)
            throw new InvalidOperationException("Một tiến trình khác đang khởi tạo CSDL. Chờ tiến trình đó hoàn tất rồi thử lại.");
    }

    private static async Task ReleaseLockAsync(MySqlConnection db, string schema)
    {
        if (db.State != System.Data.ConnectionState.Open) return;
        try
        {
            using var command = new MySqlCommand("SELECT RELEASE_LOCK(@name)", db) { CommandTimeout = 5 };
            command.Parameters.AddWithValue("@name", LockName(schema));
            await command.ExecuteScalarAsync(CancellationToken.None);
        }
        catch (MySqlException) { /* Closing the unpooled connection also releases the advisory lock. */ }
    }

    private static async Task<bool> HasObjectsAsync(MySqlConnection db, string schema, CancellationToken ct)
    {
        using var command = new MySqlCommand("SELECT (SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=@schema)+(SELECT COUNT(*) FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA=@schema)", db);
        command.Parameters.AddWithValue("@schema", schema);
        return Convert.ToInt32(await command.ExecuteScalarAsync(ct)) != 0;
    }

    private static async Task<bool> NeedsLegacyRoleUpgradeAsync(MySqlConnection db, string schema, CancellationToken ct)
    {
        using var command = new MySqlCommand("SELECT c.CHECK_CLAUSE FROM information_schema.CHECK_CONSTRAINTS c JOIN information_schema.TABLE_CONSTRAINTS t USING (CONSTRAINT_SCHEMA,CONSTRAINT_NAME) WHERE t.TABLE_SCHEMA=@schema AND t.TABLE_NAME='TaiKhoan' AND c.CONSTRAINT_NAME='RB_TaiKhoan_2'", db);
        command.Parameters.AddWithValue("@schema", schema);
        var clause = Convert.ToString(await command.ExecuteScalarAsync(ct)) ?? "";
        // MySQL 8 may escape quotes in INFORMATION_SCHEMA.CHECK_CONSTRAINTS.
        var normalized = Regex.Replace(clause.Replace("\\'", "'"), @"`|_utf8mb4|\s+", "", RegexOptions.IgnoreCase);
        if (Regex.IsMatch(normalized, @"^\(*VaiTroIN\('QUAN_TRI','QUAN_LY_THU_VIEN','BIEN_MUC','THU_THU','DOC_GIA'\)\)*$", RegexOptions.IgnoreCase)) return false;
        if (Regex.IsMatch(normalized, @"^\(*VaiTroIN\('QUAN_TRI','QUAN_LY_THU_VIEN','THU_THU','DOC_GIA'\)\)*$", RegexOptions.IgnoreCase)) return true;
        throw Incompatible("ràng buộc vai trò tài khoản", ["RB_TaiKhoan_2"]);
    }

    private static async Task<bool> NeedsLegacyBorrowTriggerUpgradeAsync(MySqlConnection db, string schema, CancellationToken ct)
    {
        using var command = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=@schema AND TRIGGER_NAME IN ('DocGia_KiemTraThem','DocGia_KiemTraSua') AND ACTION_STATEMENT LIKE '%KiemTraQuanLy%'",
            db);
        command.Parameters.AddWithValue("@schema", schema);
        return Convert.ToInt32(await command.ExecuteScalarAsync(ct)) > 0;
    }

    private static async Task<bool> ValidateSchemaAsync(MySqlConnection db, string schema, CancellationToken ct, bool allowLegacyLoginProcedure = false)
    {
        var expected = Definition.Value;
        var missingLoginProcedure = false;
        var actual = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using (var command = new MySqlCommand("SELECT TABLE_NAME,COLUMN_NAME,DATA_TYPE FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=@schema", db))
        {
            command.Parameters.AddWithValue("@schema", schema);
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct)) actual[reader.GetString(0) + "." + reader.GetString(1)] = reader.GetString(2);
        }
        var missingColumns = expected.Columns.Where(x => !actual.TryGetValue(x.Key, out var type) || !type.Equals(x.Value, StringComparison.OrdinalIgnoreCase)).Select(x => x.Key).ToArray();
        if (missingColumns.Length != 0) throw Incompatible("cột/bảng", missingColumns);

        foreach (var (catalog, schemaColumn, nameColumn, names) in new[]
        {
            ("ROUTINES", "ROUTINE_SCHEMA", "ROUTINE_NAME", expected.Routines),
            ("TRIGGERS", "TRIGGER_SCHEMA", "TRIGGER_NAME", expected.Triggers),
            ("VIEWS", "TABLE_SCHEMA", "TABLE_NAME", expected.Views),
            ("TABLE_CONSTRAINTS", "CONSTRAINT_SCHEMA", "CONSTRAINT_NAME", expected.Constraints),
            ("STATISTICS", "TABLE_SCHEMA", "INDEX_NAME", expected.Indexes)
        })
        {
            using var command = new MySqlCommand($"SELECT {nameColumn} FROM information_schema.{catalog} WHERE {schemaColumn}=@schema", db);
            command.Parameters.AddWithValue("@schema", schema);
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct)) found.Add(reader.GetString(0));
            var missing = names.Where(x => !found.Contains(x)).ToArray();
            if (missing.Length == 0) continue;
            if (allowLegacyLoginProcedure && catalog == "ROUTINES" && missing.Length == 1 &&
                missing[0].Equals(LegacyLoginProcedure, StringComparison.OrdinalIgnoreCase))
                missingLoginProcedure = true;
            else throw Incompatible(catalog, missing);
        }
        return missingLoginProcedure;
    }

    private static InvalidOperationException Incompatible(string kind, IReadOnlyCollection<string> missing) => new(
        $"CSDL đã có cấu trúc không phù hợp hoặc khởi tạo chưa hoàn tất. Thiếu/sai {kind}: {string.Join(", ", missing.Take(6))}. Không ghi đè dữ liệu. Hãy kiểm tra/khôi phục CSDL đúng phiên bản hoặc chọn tên CSDL mới.");

    private static string ConnectionError(int number) => number switch
    {
        0 => "Không kết nối hoặc đăng nhập được MySQL. Kiểm tra MySQL Server đang chạy, địa chỉ/cổng và tài khoản/mật khẩu MySQL.",
        1045 => "Không đăng nhập được MySQL. Kiểm tra tài khoản và mật khẩu MySQL.",
        1044 or 1142 or 1227 or 1370 => "Tài khoản MySQL chưa đủ quyền khởi tạo/kiểm tra CSDL. Lần đầu cần quyền CREATE, ALTER, INDEX, INSERT, CREATE ROUTINE, TRIGGER và CREATE VIEW trên schema đã chọn.",
        1049 => "Chưa tìm thấy CSDL đã chọn. Khởi tạo CSDL trước khi tạo tài khoản quản trị.",
        2002 or 2003 or 1042 => "Không kết nối được MySQL. Kiểm tra MySQL Server đang chạy, địa chỉ, cổng và chế độ SSL (ưu tiên Preferred).",
        _ => $"MySQL không hoàn tất thao tác (mã {number}). Kiểm tra kết nối, quyền và trạng thái CSDL; chương trình không xóa dữ liệu."
    };

    private static void ValidateName(string name)
    {
        // Restrict names to MySQL identifiers the UI can reliably display; quoting still protects SQL.
        if (string.IsNullOrWhiteSpace(name) || name.Length > 64 || name.Any(c => !(char.IsAsciiLetterOrDigit(c) || c == '_')))
            throw new ArgumentException("Tên CSDL chỉ gồm chữ không dấu, số hoặc dấu gạch dưới, tối đa 64 ký tự.");
    }
    private static string Quote(string name) => "`" + name.Replace("`", "``", StringComparison.Ordinal) + "`";

    private sealed record SchemaDefinition(IReadOnlyList<string> Statements, Dictionary<string, string> Columns,
        HashSet<string> Routines, HashSet<string> Triggers, HashSet<string> Views, HashSet<string> Constraints, HashSet<string> Indexes);

    private static SchemaDefinition ReadDefinition()
    {
        using var stream = typeof(DatabaseBootstrapper).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("Thiếu cấu trúc CSDL được đóng gói trong server.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var sql = reader.ReadToEnd();
        var statements = new List<string>();
        var buffer = new StringBuilder();
        var delimiter = ";";
        // Canonical bundled script has one statement per delimiter-terminated line.
        // Routine bodies contain semicolons, so splitting on ';' would corrupt them.
        foreach (var line in sql.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("DELIMITER ", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(buffer.ToString())) throw new InvalidOperationException("Chỉ thị DELIMITER không hợp lệ trong cấu trúc CSDL.");
                delimiter = trimmed[10..].Trim();
                continue;
            }
            buffer.AppendLine(line);
            if (!trimmed.EndsWith(delimiter, StringComparison.Ordinal)) continue;
            var statement = buffer.ToString().TrimEnd();
            statement = statement[..^delimiter.Length];buffer.Clear();
            if (Regex.IsMatch(statement, @"^\s*(CREATE DATABASE|USE)\b", RegexOptions.IgnoreCase)) continue;
            statements.Add(statement);
        }
        if (!string.IsNullOrWhiteSpace(buffer.ToString())) throw new InvalidOperationException("Cấu trúc CSDL kết thúc giữa một câu lệnh.");
        var columns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match table in Regex.Matches(sql, @"CREATE TABLE (\w+)\s*\(([\s\S]*?)\) ENGINE=", RegexOptions.IgnoreCase))
            foreach (Match column in Regex.Matches(table.Groups[2].Value, @"^\s+(\w+)\s+(INT|BIGINT|SMALLINT|TINYINT|BOOLEAN|VARCHAR|CHAR|VARBINARY|JSON|DATETIME|DATE|DECIMAL|TEXT)\b", RegexOptions.Multiline | RegexOptions.IgnoreCase))
                columns[table.Groups[1].Value + "." + column.Groups[1].Value] = column.Groups[2].Value.Equals("BOOLEAN", StringComparison.OrdinalIgnoreCase) ? "tinyint" : column.Groups[2].Value.ToLowerInvariant();
        HashSet<string> Names(string pattern) => Regex.Matches(sql, pattern, RegexOptions.IgnoreCase).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // MySQL always calls a primary-key constraint PRIMARY, even when DDL supplies a symbol.
        var definition = new SchemaDefinition(statements, columns, Names(@"CREATE PROCEDURE (\w+)"), Names(@"CREATE TRIGGER (\w+)"), Names(@"CREATE VIEW (\w+)"), Names(@"\bCONSTRAINT (\w+)\s+(?:FOREIGN KEY|CHECK|UNIQUE)\b"), Names(@"CREATE INDEX (\w+)"));
        if (columns.Keys.Select(x => x.Split('.')[0]).Distinct().Count() != 20 || columns.Count != 160 || definition.Views.Count == 0 || definition.Routines.Count == 0)
            throw new InvalidOperationException("Cấu trúc CSDL đóng gói không khớp phiên bản của server.");
        return definition;
    }
}
