using MySql.Data.MySqlClient;
using ThuVienDAU.Configuration;
using ThuVienDAU.Models;
using ThuVienDAU.Server.Services;
using ThuVienDAU.Server.Modules.TV1_HuynhCongThu.DG;

internal static class ImportAccountChecks
{
    internal static async Task Run(DatabaseOptions options, AuthenticationService authentication, string password, Action<bool, string> check)
    {
        async Task<object?> Sql(string text, params (string Name, object Value)[] parameters)
        {
            await using var db = new MySqlConnection(options.BuildConnectionString());
            await db.OpenAsync();
            using var command = new MySqlCommand(text, db);
            foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
            return await command.ExecuteScalarAsync();
        }
        var manager = await authentication.LoginAsync(new LoginRequest("fixture-QUAN_LY_THU_VIEN", password), CancellationToken.None);
        var importer = new ReaderImportService(options, authentication);
        ReaderImportRow Student(string code, string? dob) => new(2, code, null, "Synthetic import student", "SINH_VIEN", null, null, null, "DANG_HOC", null, dob);
        ReaderImportCommand Batch(params ReaderImportRow[] rows) => new(Guid.NewGuid().ToString("N"), rows);
        Task<ReaderImportResult> Commit(ReaderImportCommand batch) => importer.CommitAsync(manager.SessionId, batch, CancellationToken.None);
        var batch = Batch(Student("000123", "01/05/2004"));
        var preview = await importer.PreviewAsync(manager.SessionId, batch, CancellationToken.None);
        check(preview.ValidRows == 1 && preview.Results[0].AccountAction == "SẼ TẠO" && preview.CreatedAccounts == 0
            && Convert.ToInt32(await Sql("SELECT COUNT(*) FROM DocGia WHERE MaDinhDanhTruong='000123'")) == 0, "import preview creates neither profile nor account");
        var committed = await Commit(batch);
        var student = await authentication.LoginAsync(new LoginRequest("000123", "01052004"), CancellationToken.None);
        check(committed.CreatedRows == 1 && committed.CreatedAccounts == 1 && student.Role == "DOC_GIA" && student.ReaderId.HasValue, "import creates linked student account with zero-padded code and ddMMyyyy password");
        var audit = Convert.ToString(await Sql("SELECT ChiTiet FROM NhatKy WHERE KhoaBanGhi=@batch", ("@batch", batch.BatchId)))!;
        check(!audit.Contains("01052004") && !audit.Contains("01/05/2004"), "import audit does not store DOB or initial password");
        try { await Commit(batch); throw new Exception("Expected duplicate batch rejection"); }
        catch (InvalidOperationException ex) { check(ex.Message.Contains("đã được xử lý"), "retry of committed import batch is rejected without duplication"); }
        var changedHash = AuthenticationService.HashPassword("ChangedFixture!2026");
        await Sql("UPDATE TaiKhoan SET MatKhauDaBam=@hash,DangHoatDong=0 WHERE IdTaiKhoan=@id", ("@hash", changedHash), ("@id", student.AccountId));
        var updated = await Commit(Batch(Student("000123", "02/06/2005")));
        check(updated.UpdatedRows == 1 && updated.CreatedAccounts == 0
            && Convert.ToString(await Sql("SELECT HEX(MatKhauDaBam) FROM TaiKhoan WHERE IdTaiKhoan=@id", ("@id", student.AccountId))) == Convert.ToHexString(changedHash)
            && Convert.ToInt32(await Sql("SELECT DangHoatDong FROM TaiKhoan WHERE IdTaiKhoan=@id", ("@id", student.AccountId))) == 0,
            "reimport preserves changed password and locked login status");
        check((await Commit(Batch(Student("000123", null)))).ValidRows == 1, "existing account can be updated without DOB");
        await Sql("INSERT INTO DocGia(MaDinhDanhTruong,HoTen,LoaiDocGia) VALUES('BACKFILL','Synthetic old profile','SINH_VIEN')");
        var backfill = await Commit(Batch(Student("BACKFILL", "29/02/2004")));
        check(backfill.CreatedRows == 0 && backfill.CreatedAccounts == 1
            && (await authentication.LoginAsync(new LoginRequest("BACKFILL", "29022004"), CancellationToken.None)).ReaderId.HasValue,
            "existing profile without account receives account and valid leap-day password");
        foreach (var (code, dob) in new[] { ("NO-DOB", ""), ("BAD-DOB", "31/02/2004"), ("FUTURE-DOB", "02/01/2100") })
        {
            var invalid = await Commit(Batch(Student(code, dob)));
            check(invalid.ErrorRows == 1 && invalid.CreatedAccounts == 0
                && Convert.ToInt32(await Sql("SELECT COUNT(*) FROM DocGia WHERE MaDinhDanhTruong=@code", ("@code", code))) == 0,
                "invalid DOB rejects row without creating profile: " + code);
        }
        await Sql("INSERT INTO TaiKhoan(TenDangNhap,MatKhauDaBam,VaiTro,DangHoatDong) VALUES('COLLIDE',@hash,'THU_THU',1)", ("@hash", changedHash));
        var mixed = await Commit(Batch(Student("COLLIDE", "01/05/2004"), Student("MIXED-VALID", "01052004")));
        check(mixed.ValidRows == 1 && mixed.ErrorRows == 1 && mixed.CreatedAccounts == 1
            && Convert.ToInt32(await Sql("SELECT COUNT(*) FROM DocGia WHERE MaDinhDanhTruong='COLLIDE'")) == 0,
            "username collision rejects affected row while other valid row imports");
        var staff = await Commit(Batch(new ReaderImportRow(2, null, "STAFF-PROFILE", "Synthetic employee", "CAN_BO", null, null, null, "DANG_CONG_TAC", null)));
        check(staff.ValidRows == 1 && staff.CreatedAccounts == 0, "employee import retains profile-only behavior");
        await Sql("CREATE TRIGGER Fixture_RejectAutoAccount BEFORE INSERT ON TaiKhoan FOR EACH ROW BEGIN IF NEW.TenDangNhap='FAIL-ACCOUNT' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Fixture account failure'; END IF; END");
        var rollback = Batch(Student("BEFORE-FAIL", "01/05/2004"), Student("FAIL-ACCOUNT", "01/05/2004"));
        try
        {
            try { await Commit(rollback); throw new Exception("Expected account creation failure"); }
            catch (MySqlException ex) { check(ex.Message.Contains("Fixture account failure"), "account insert failure is propagated"); }
            check(Convert.ToInt32(await Sql("SELECT COUNT(*) FROM DocGia WHERE MaDinhDanhTruong IN ('BEFORE-FAIL','FAIL-ACCOUNT')")) == 0
                && Convert.ToInt32(await Sql("SELECT COUNT(*) FROM TaiKhoan WHERE TenDangNhap IN ('BEFORE-FAIL','FAIL-ACCOUNT')")) == 0
                && Convert.ToInt32(await Sql("SELECT COUNT(*) FROM NhatKy WHERE KhoaBanGhi=@batch", ("@batch", rollback.BatchId))) == 0,
                "account failure rolls back profiles, accounts and batch audit together");
        }
        finally { await Sql("DROP TRIGGER Fixture_RejectAutoAccount"); }
    }
}
