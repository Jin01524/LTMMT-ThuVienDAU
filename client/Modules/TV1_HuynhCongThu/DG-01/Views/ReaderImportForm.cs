using System.Text;
using ThuVienDAU.Models;
using ThuVienDAU.Services;

namespace ThuVienDAU.Forms;

public sealed partial class ReaderImportForm : StyledForm
{
    private readonly ReaderImportClientService service;
    private readonly SessionContext sessionContext;
    private readonly DataGridView grid = new();
    private readonly Label summary = new();
    private IReadOnlyList<ReaderImportRow> rows = Array.Empty<ReaderImportRow>();
    private ReaderImportCommand? previewCommand;
    private readonly Button selectButton = new() { Text = "Chọn Excel/CSV…", AutoSize = true };
    private readonly Button previewButton = new() { Text = "Kiểm tra / xem trước", AutoSize = true, Enabled = false };
    private readonly Button importButton = new() { Text = "Xác nhận nhập dòng hợp lệ", AutoSize = true, Enabled = false };
    private readonly Button exportButton = new() { Text = "Xuất dòng lỗi…", AutoSize = true, Enabled = false };
    private readonly UiGridPager pager;
    private IReadOnlyList<ReaderImportRowResult> currentResults = Array.Empty<ReaderImportRowResult>();

    public ReaderImportForm(ReaderImportClientService service, SessionContext sessionContext)
    {
        this.service = service;
        this.sessionContext = sessionContext;
        pager = UiGridPager.Attach(grid);
        InitializeUi();
        ConfigureRefresh(async () => { if (previewCommand is not null) await PreviewAsync(importButton, exportButton); });
    }

    private void InitializeUi()
    {
        Text = "DG-01 · Nhập hồ sơ độc giả";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(900, 520);
        ClientSize = new Size(1100, 650);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(8), WrapContents = false };
        selectButton.Click += (_, _) => SelectFile(previewButton, importButton, exportButton);
        previewButton.Click += async (_, _) => await PreviewAsync(importButton, exportButton);
        importButton.Click += async (_, _) => await CommitAsync(importButton, exportButton);
        exportButton.Click += (_, _) => ExportErrors();
        toolbar.Controls.AddRange([selectButton, previewButton, importButton, exportButton]);

        summary.Dock = DockStyle.Top;
        summary.Height = 36;
        summary.Padding = new Padding(12, 8, 0, 0);
        summary.Text = "Chọn .xlsx hoặc .csv. Không dùng cột Khóa học; khóa sinh viên tự suy ra từ 2 chữ số đầu của MSSV.";

        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells;
        pager.SetItems(Array.Empty<ReaderImportRowResult>());
        grid.DataBindingComplete += (_, _) =>
        {
            foreach (var (key, title) in new[] { ("RowNumber", "Dòng"), ("SchoolCode", "Mã trường"), ("Action", "Hồ sơ"), ("Error", "Lỗi"), ("AccountAction", "Tài khoản") })
                if (grid.Columns[key] is { } column) column.HeaderText = title;
        };

        Controls.Add(grid);
        Controls.Add(summary);
        Controls.Add(toolbar);
    }

    private void SelectFile(Button previewButton, Button importButton, Button exportButton)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Chọn danh sách độc giả",
            Filter = "Excel hoặc CSV (*.xlsx;*.csv)|*.xlsx;*.csv|Excel (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            rows = service.ReadFile(dialog.FileName);
            previewCommand = new ReaderImportCommand(Guid.NewGuid().ToString("N"), rows.ToArray());
            currentResults = rows.Select(row => new ReaderImportRowResult(row.RowNumber,
                string.IsNullOrEmpty(row.MaSinhVien) ? row.MaGiangVien ?? "" : row.MaSinhVien,
                "CHỜ KIỂM TRA", null)).ToList();
            pager.SetItems(currentResults);
            summary.Text = $"Đã đọc {rows.Count} dòng. Chưa ghi dữ liệu vào CSDL.";
            previewButton.Enabled = true;
            importButton.Enabled = false;
            exportButton.Enabled = false;
        }
        catch (Exception exception)
        {
            UiDialog.Show(this, exception.Message, "Không đọc được file", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task PreviewAsync(Button importButton, Button exportButton)
    {
        var session = sessionContext.Current;
        if (session is null || previewCommand is null) return;
        try
        {
            var result = await service.PreviewAsync(session.SessionId, previewCommand);
            ShowResult(result);
            importButton.Enabled = result.ValidRows > 0;
            exportButton.Enabled = result.ErrorRows > 0;
        }
        catch (Exception exception)
        {
            UiDialog.Show(this, exception.Message, "Không kiểm tra được file", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task CommitAsync(Button importButton, Button exportButton)
    {
        var session = sessionContext.Current;
        if (session is null || previewCommand is null) return;
        if (UiDialog.Show(this, "Nhập dòng hợp lệ và tự cấp tài khoản sinh viên chưa có: tên đăng nhập = MSSV, mật khẩu ban đầu = ngày sinh ddMMyyyy. Tài khoản đã có được giữ nguyên. Tiếp tục?",
                "Xác nhận nhập độc giả", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        importButton.Enabled = false;
        selectButton.Enabled = previewButton.Enabled = exportButton.Enabled = false;
        UseWaitCursor = true;
        try
        {
            var result = await service.CommitAsync(session.SessionId, previewCommand);
            ShowResult(result);
            exportButton.Enabled = result.ErrorRows > 0;
            UiDialog.Show(this,
                $"Đã nhập {result.ValidRows} dòng (thêm mới {result.CreatedRows}, cập nhật {result.UpdatedRows}); {result.ErrorRows} dòng lỗi không được ghi.\nĐã tự cấp {result.CreatedAccounts} tài khoản sinh viên. Tên đăng nhập: MSSV; mật khẩu ban đầu: ngày sinh ddMMyyyy.",
                "Kết quả nhập", MessageBoxButtons.OK, MessageBoxIcon.Information);
            previewCommand = null;
            if (result.ErrorRows == 0)
            {
                rows = [];
                currentResults = [];
                pager.SetItems(currentResults);
                summary.Text = $"Đã nhập xong {result.ValidRows} dòng hợp lệ. Sẵn sàng chọn tệp mới.";
            }
        }
        catch (Exception exception)
        {
            UiDialog.Show(this, exception.Message, "Không hoàn tất nhập", MessageBoxButtons.OK, MessageBoxIcon.Error);
            importButton.Enabled = true;
        }
        finally
        {
            UseWaitCursor = false;
            selectButton.Enabled = true;
            previewButton.Enabled = previewCommand is not null;
            exportButton.Enabled = currentResults.Any(row => !string.IsNullOrWhiteSpace(row.Error));
        }
    }

    private void ShowResult(ReaderImportResult result)
    {
        currentResults = result.Results;
        pager.SetItems(currentResults);
        summary.Text = $"Tổng {result.TotalRows} · hợp lệ {result.ValidRows} · lỗi {result.ErrorRows} · thêm {result.CreatedRows} · cập nhật {result.UpdatedRows} · tài khoản mới {result.CreatedAccounts}";
    }

    private void ExportErrors()
    {
        if (currentResults.Count == 0) return;
        var errors = currentResults.Where(row => !string.IsNullOrWhiteSpace(row.Error)).ToArray();
        if (errors.Length == 0) return;
        using var dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "DG01_dong_loi.csv", AddExtension = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var builder = new StringBuilder("Dong,MaTruong,TrangThai,MoTaLoi\r\n");
            foreach (var error in errors)
                builder.Append(Csv(error.RowNumber.ToString())).Append(',')
                    .Append(Csv(error.SchoolCode)).Append(',')
                    .Append(Csv(error.Action)).Append(',')
                    .Append(Csv(error.Error ?? "")).Append("\r\n");
            File.WriteAllText(dialog.FileName, builder.ToString(), new UTF8Encoding(true));
        }
        catch (Exception exception)
        {
            UiDialog.Show(this, exception.Message, "Không xuất được file lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string Csv(string value)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r') value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
