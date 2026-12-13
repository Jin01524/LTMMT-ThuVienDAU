using System.Text;
using ThuVienDAU.Models;
using ThuVienDAU.Services;

namespace ThuVienDAU.Forms;

public sealed partial class ReaderReportForm : StyledForm
{
    private readonly ReaderReportClientService service;
    private readonly SessionContext sessionContext;
    private readonly ComboBox typeBox = new();
    private readonly TextBox facultyBox = new() { PlaceholderText = "Tất cả khoa" };
    private readonly TextBox majorBox = new() { PlaceholderText = "Tất cả ngành" };
    private readonly ContextMenuStrip facultyMenu = new() { ShowImageMargin = false };
    private readonly ContextMenuStrip majorMenu = new() { ShowImageMargin = false };
    private ReaderFormOptions? cachedOptions;
    private int? selectedFacultyId;
    private readonly DateTimePicker fromPicker = new();
    private readonly DateTimePicker toPicker = new();
    private readonly Label summaryLabel = new();
    private readonly DataGridView groupsGrid = CreateGrid();
    private readonly DataGridView readersGrid = CreateGrid();
    private readonly DataGridView activityGrid = CreateGrid();
    private readonly UiGridPager groupsPager;
    private readonly UiGridPager readersPager;
    private readonly UiGridPager activityPager;
    private ReaderReportResult? currentReport;

    public ReaderReportForm(ReaderReportClientService service, SessionContext sessionContext)
    {
        this.service = service;
        this.sessionContext = sessionContext;
        groupsPager = UiGridPager.Attach(groupsGrid);
        readersPager = UiGridPager.Attach(readersGrid);
        activityPager = UiGridPager.Attach(activityGrid);
        InitializeUi();
        Ui.MakeDropdown(facultyBox, OpenFacultyMenuAsync);
        Ui.MakeDropdown(majorBox, OpenMajorMenuAsync);
        ConfigureRefresh(LoadReportAsync);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { facultyMenu.Dispose(); majorMenu.Dispose(); }
        base.Dispose(disposing);
    }

    private async Task<ReaderFormOptions?> EnsureOptionsAsync()
    {
        if (cachedOptions is not null || sessionContext.Current is null) return cachedOptions;
        try { cachedOptions = await service.GetFormOptionsAsync(sessionContext.Current.SessionId); }
        catch (Exception exception)
        {
            UiDialog.Show(this, exception.Message, "Báo cáo độc giả", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        return cachedOptions;
    }

    private async Task OpenFacultyMenuAsync()
    {
        majorMenu.Close();
        if (facultyMenu.Visible) { facultyMenu.Close(); return; }
        var opts = await EnsureOptionsAsync();
        if (opts is null || IsDisposed) return;
        facultyMenu.Items.Clear();
        var all = new ToolStripMenuItem("(Tất cả khoa)") { Checked = string.IsNullOrWhiteSpace(facultyBox.Text) };
        all.Click += (_, _) => { selectedFacultyId = null; facultyBox.Text = ""; majorBox.Text = ""; };
        facultyMenu.Items.Add(all);
        if (opts.Faculties.Count > 0) facultyMenu.Items.Add(new ToolStripSeparator());
        foreach (var f in opts.Faculties)
        {
            var picked = f;
            var item = new ToolStripMenuItem($"{picked.Name} ({picked.Code})")
            {
                Checked = string.Equals(facultyBox.Text.Trim(), picked.Name, StringComparison.OrdinalIgnoreCase)
            };
            item.Click += (_, _) =>
            {
                if (selectedFacultyId != picked.FacultyId) majorBox.Text = "";
                selectedFacultyId = picked.FacultyId;
                facultyBox.Text = picked.Name;
            };
            facultyMenu.Items.Add(item);
        }
        Ui.ShowDropdownMenu(facultyBox, facultyMenu);
    }

    private async Task OpenMajorMenuAsync()
    {
        facultyMenu.Close();
        if (majorMenu.Visible) { majorMenu.Close(); return; }
        var opts = await EnsureOptionsAsync();
        if (opts is null || IsDisposed) return;
        majorMenu.Items.Clear();
        var all = new ToolStripMenuItem("(Tất cả ngành)") { Checked = string.IsNullOrWhiteSpace(majorBox.Text) };
        all.Click += (_, _) => majorBox.Text = "";
        majorMenu.Items.Add(all);
        var majors = selectedFacultyId.HasValue
            ? opts.Majors.Where(m => m.FacultyId == selectedFacultyId.Value).ToArray()
            : opts.Majors.ToArray();
        if (majors.Length > 0) majorMenu.Items.Add(new ToolStripSeparator());
        foreach (var m in majors)
        {
            var picked = m;
            var item = new ToolStripMenuItem($"{picked.Code} · {picked.Name}")
            {
                Checked = string.Equals(majorBox.Text.Trim(), picked.Name, StringComparison.OrdinalIgnoreCase)
            };
            item.Click += (_, _) => majorBox.Text = picked.Name;
            majorMenu.Items.Add(item);
        }
        Ui.ShowDropdownMenu(majorBox, majorMenu);
    }

    private void InitializeUi()
    {
        Text = "Thống kê độc giả và nhật ký";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(920, 600);
        ClientSize = new Size(1180, 760);

        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 110, Padding = new Padding(12), WrapContents = true };
        typeBox.DropDownStyle = ComboBoxStyle.DropDownList;
        typeBox.Items.AddRange(["Tất cả loại", "SINH_VIEN", "CAN_BO", "GIANG_VIEN", "TRO_GIANG", "CNV"]);
        typeBox.SelectedIndex = 0;
        facultyBox.Width = 180;
        facultyBox.PlaceholderText = "Tất cả khoa";
        majorBox.Width = 180;
        majorBox.PlaceholderText = "Tất cả ngành";
        fromPicker.Format = DateTimePickerFormat.Short;
        toPicker.Format = DateTimePickerFormat.Short;
        fromPicker.Value = DateTime.Today.AddDays(-30);
        toPicker.Value = DateTime.Today;
        var loadButton = new Button { Text = "Tạo báo cáo", Width = 110, Height = 30 };
        loadButton.Click += async (_, _) => await LoadReportAsync();
        var exportButton = new Button { Text = "Xuất CSV", Width = 95, Height = 30 };
        exportButton.Click += (_, _) => ExportCsv();
        filters.Controls.AddRange([new Label { Text = "Đối tượng", AutoSize = true, Padding = new Padding(0, 8, 0, 0) },
            typeBox, facultyBox, majorBox,
            new Label { Text = "Nhật ký từ", AutoSize = true, Padding = new Padding(0, 8, 0, 0) }, fromPicker,
            new Label { Text = "đến", AutoSize = true, Padding = new Padding(0, 8, 0, 0) }, toPicker,
            loadButton, exportButton]);

        var tabs = new TabControl { Dock = DockStyle.Fill };
        var summaryTab = new TabPage("Thống kê");
        summaryLabel.Dock = DockStyle.Top;
        summaryLabel.Height = 54;
        summaryLabel.Padding = new Padding(12);
        groupsGrid.Dock = DockStyle.Fill;
        summaryTab.Controls.Add(groupsGrid);
        summaryTab.Controls.Add(summaryLabel);
        var readersTab = new TabPage("Danh sách đã lọc");
        readersGrid.Dock = DockStyle.Fill;
        readersTab.Controls.Add(readersGrid);
        var activityTab = new TabPage("Nhật ký độc giả");
        activityGrid.Dock = DockStyle.Fill;
        activityTab.Controls.Add(activityGrid);
        tabs.TabPages.AddRange([summaryTab, readersTab, activityTab]);
        Controls.Add(tabs);
        Controls.Add(filters);
    }

    private async Task LoadReportAsync()
    {
        if (sessionContext.Current is null) return;
        try
        {
            var from = fromPicker.Value.Date;
            var to = toPicker.Value.Date.AddDays(1);
            currentReport = await service.GetAsync(sessionContext.Current.SessionId,
                typeBox.SelectedIndex == 0 ? null : typeBox.SelectedItem?.ToString(),
                facultyBox.Text, majorBox.Text, from, to);
            summaryLabel.Text = $"Tổng {currentReport.TotalReaders}; hồ sơ hoạt động {currentReport.ActiveProfiles}; " +
                $"đang có quyền mượn {currentReport.BorrowEnabled}. Kỳ ngày lọc áp dụng cho nhật ký hồ sơ.";
            var groups = currentReport.ByType.Concat(currentReport.ByFaculty).Concat(currentReport.ByMajor).ToList();
            groupsPager.SetItems(groups, resetPage: false);
            readersPager.SetItems(currentReport.Readers, resetPage: false);
            activityPager.SetItems(currentReport.Activity, resetPage: false);
            if (currentReport.ReaderListTruncated)
            {
                UiDialog.Show(this, "Danh sách vượt quá 5.000 hồ sơ; hãy thu hẹp bộ lọc trước khi xuất.",
                    "Báo cáo bị giới hạn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        catch (Exception exception)
        {
            UiDialog.Show(this, exception.Message, "Báo cáo độc giả", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ExportCsv()
    {
        if (currentReport is null)
        {
            UiDialog.Show(this, "Hãy tạo báo cáo trước khi xuất.", "Xuất báo cáo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (currentReport.ReaderListTruncated)
        {
            UiDialog.Show(this, "Danh sách hiện bị giới hạn 5.000 dòng; hãy thu hẹp bộ lọc rồi xuất lại.",
                "Không thể xuất đầy đủ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new SaveFileDialog { Filter = "CSV UTF-8 (*.csv)|*.csv", FileName = "BaoCaoDocGia.csv" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        var builder = new StringBuilder();
        builder.AppendLine("MaTheTruong,HoTen,LoaiDocGia,Khoa,Nganh,TrangThaiHoSo,DuocMuon,SoBanDangMuon,ViPhamChuaXuLy");
        foreach (var reader in currentReport.Readers)
        {
            builder.AppendLine(string.Join(',', new[]
            {
                Csv(reader.SchoolId), Csv(reader.Name), Csv(reader.ReaderType), Csv(reader.Faculty), Csv(reader.Major),
                Csv(reader.ProfileStatus), Csv(reader.CanBorrow ? "Co" : "Khong"),
                Csv(reader.ActiveLoans.ToString()), Csv(reader.UnresolvedFines.ToString())
            }));
        }
        File.WriteAllText(dialog.FileName, builder.ToString(), new UTF8Encoding(true));
        UiDialog.Show(this, $"Đã xuất {currentReport.Readers.Count} hồ sơ theo đúng bộ lọc.", "Xuất báo cáo",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static string Csv(string? value)
    {
        value ??= "";
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@') value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static DataGridView CreateGrid() => new()
    {
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells
    };
}
