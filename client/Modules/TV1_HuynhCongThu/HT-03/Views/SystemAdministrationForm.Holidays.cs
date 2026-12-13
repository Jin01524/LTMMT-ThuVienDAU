using System.Globalization;
using System.Text.Json;
using ThuVienDAU.Models;

namespace ThuVienDAU.Forms;

public sealed partial class SystemAdministrationForm
{
    private Control holidayContent = null!;
    private readonly DateTimePicker holidayFrom = new() { Name = "holidayFrom", Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" };
    private readonly DateTimePicker holidayTo = new() { Name = "holidayTo", Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" };
    private readonly DataGridView holidayGrid = new() { Name = "holidayGrid", ReadOnly = true, AllowUserToAddRows = false,
        AllowUserToDeleteRows = false, MultiSelect = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoGenerateColumns = false, RowHeadersVisible = false };
    private readonly CheckBox holidayConfirmed = new() { Name = "holidayConfirmed", Text = "Đã kiểm tra và xác nhận danh sách ngày lễ/Tết miễn phạt", Height = 36 };
    private readonly Label holidayStatus = Ui.Label("Đang chờ tải lịch từ máy chủ.", 13, false, 44);
    private readonly SortedSet<DateOnly> holidayDates = [];
    private string holidayRevision = "";
    private bool holidayDirty;
    private readonly Button saveHolidayButton = new() { Text = "Lưu cấu hình" };

    private Control CreateHolidayEditor()
    {
        holidayGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Date", HeaderText = "Ngày miễn phạt", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        holidayGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Year", HeaderText = "Năm", Width = 100 });
        holidayConfirmed.CheckedChanged += (_, _) => holidayDirty = true;
        saveHolidayButton.Click += async (_, _) => await SaveHolidayCalendarAsync();
        holidayFrom.Value = DateTime.Today;
        holidayTo.Value = DateTime.Today;
        return Ui.Stack(
            Ui.Note("Chọn khoảng ngày nghỉ theo lịch trường, rồi bấm Thêm khoảng ngày.\nNhập thêm ngày nghỉ bù nếu có; danh sách không tự lặp hằng năm."),
            new UiColumns(Ui.Field("Từ ngày", holidayFrom), Ui.Field("Đến ngày", holidayTo)),
            Ui.Actions(Ui.Button("Thêm khoảng ngày", AddHolidayRange), Ui.Button("Xóa ngày đã chọn", RemoveSelectedHolidays)),
            Ui.Grid(holidayGrid, 200), holidayConfirmed, holidayStatus,
            Ui.Note("Chỉ miễn phạt các ngày trong danh sách; Thứ Bảy/Chủ nhật không tự miễn.\nLịch đã xác nhận cũng dùng để chặn giao dịch mượn/trả vào ngày nghỉ.", "warn"),
            Ui.Actions(Ui.AsyncButton("Tải lại lịch", ReloadHolidayCalendarAsync), saveHolidayButton));
    }

    private void AddHolidayRange()
    {
        var from = DateOnly.FromDateTime(holidayFrom.Value);
        var to = DateOnly.FromDateTime(holidayTo.Value);
        var count = to.DayNumber - from.DayNumber + 1;
        if (count is < 1 or > 366)
        {
            UiDialog.Show(this, "Chọn khoảng ngày hợp lệ, tối đa 366 ngày mỗi lần thêm.", "Ngày lễ/Tết", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var additions = Enumerable.Range(0, count).Select(from.AddDays).Where(d => !holidayDates.Contains(d)).ToArray();
        if (holidayDates.Count + additions.Length > 10000)
        {
            UiDialog.Show(this, "Danh sách tối đa 10.000 ngày.", "Ngày lễ/Tết", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        holidayDates.UnionWith(additions);
        if (additions.Length > 0) MarkHolidayChanged();
        RefreshHolidayGrid();
    }

    private void RemoveSelectedHolidays()
    {
        var selected = holidayGrid.SelectedRows.Cast<DataGridViewRow>().Select(r => (DateOnly)r.Tag!).ToArray();
        foreach (var day in selected) holidayDates.Remove(day);
        if (selected.Length > 0) MarkHolidayChanged();
        RefreshHolidayGrid();
    }

    private void MarkHolidayChanged()
    {
        holidayConfirmed.Checked = false;
        holidayDirty = true;
        holidayStatus.Text = "Có thay đổi chưa lưu. Kiểm tra danh sách và đánh dấu xác nhận trước khi áp dụng tính phạt.";
    }

    private void RefreshHolidayGrid()
    {
        try
        {
            if (holidayGrid.CurrentCell is not null) holidayGrid.CurrentCell = null;
        }
        catch (InvalidOperationException) { }
        holidayGrid.Rows.Clear();
        foreach (var day in holidayDates)
        {
            var index = holidayGrid.Rows.Add(day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), day.Year);
            holidayGrid.Rows[index].Tag = day;
        }
        holidayGrid.ClearSelection();
    }

    private void ApplyConfiguration(SystemConfigurationInfo configuration)
    {
        using var document = JsonDocument.Parse(configuration.Json);
        holidayDates.Clear();
        foreach (var date in document.RootElement.GetProperty("NgayLeTetMienPhat").EnumerateArray())
            holidayDates.Add(DateOnly.ParseExact(date.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture));
        holidayConfirmed.Checked = document.RootElement.GetProperty("DaXacNhanLichMienPhat").GetBoolean();
        holidayRevision = configuration.Revision;
        holidayDirty = false;
        ApplyOpeningHours(document.RootElement);
        ApplyBorrowRules(document.RootElement);
        RefreshHolidayGrid();
        holidayStatus.Text = $"Đã tải {holidayDates.Count} ngày. " + (holidayConfirmed.Checked
            ? "Lịch đã xác nhận; tự động loại các ngày này khi tính phạt."
            : "Lịch chưa xác nhận; chưa được chốt phạt quá hạn sinh viên.");
        configurationText.Text = configuration.Json;
        pendingList.Items.Clear();
        foreach (var pending in configuration.PendingDecisions) pendingList.Items.Add(pending);
    }

    private async Task ReloadHolidayCalendarAsync()
    {
        if (holidayDirty && UiDialog.Show(this, "Bỏ thay đổi chưa lưu và tải lại lịch từ máy chủ?", "Tải lại lịch", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        await LoadConfigurationAsync();
    }

    private async Task SaveHolidayCalendarAsync()
    {
        var session = sessionContext.Current;
        if (session is null) return;
        if (string.IsNullOrEmpty(holidayRevision))
        {
            UiDialog.Show(this, "Chưa tải được cấu hình hoặc máy chủ chưa cập nhật chức năng lưu lịch. Hãy cập nhật máy chủ và tải lại.", "Lịch lễ/Tết", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        holidayContent.Enabled = false;
        saveHolidayButton.Enabled = false;
        try
        {
            var update = new HolidayCalendarUpdate(holidayDates.Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToArray(), holidayConfirmed.Checked, holidayRevision);
            ApplyConfiguration(await service.SaveHolidayCalendarAsync(session.SessionId, update));
            UiDialog.Show(this, holidayConfirmed.Checked
                ? "Đã lưu lịch. Các ngày đã cấu hình sẽ tự động được loại khi tính phạt mới; phiếu đã lập giữ nguyên."
                : "Đã lưu lịch chưa xác nhận. Khi kiểm tra xong, đánh dấu xác nhận rồi lưu để áp dụng tính phạt.", "Đã lưu lịch lễ/Tết", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            UiDialog.Show(this, exception.Message, "Không lưu được lịch lễ/Tết", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (!holidayContent.IsDisposed) holidayContent.Enabled = true;
            if (!saveHolidayButton.IsDisposed) saveHolidayButton.Enabled = true;
        }
    }
}
