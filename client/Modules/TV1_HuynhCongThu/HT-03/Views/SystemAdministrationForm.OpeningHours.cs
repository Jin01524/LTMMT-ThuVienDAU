using System.Globalization;
using System.Text.Json;
using ThuVienDAU.Models;

namespace ThuVienDAU.Forms;

public sealed partial class SystemAdministrationForm
{
    private sealed class OpeningDayRow
    {
        public required string Key { get; init; }
        public required string FallbackKey { get; init; }
        public required string Label { get; init; }
        public required CheckBox OpenBox { get; init; }
        public required DateTimePicker MorningOpen { get; init; }
        public required DateTimePicker MorningClose { get; init; }
        public required CheckBox AfternoonBox { get; init; }
        public required DateTimePicker AfternoonOpen { get; init; }
        public required DateTimePicker AfternoonClose { get; init; }
    }

    private Control openingHoursContent = null!;
    private readonly List<OpeningDayRow> openingRows = [];
    private readonly NumericUpDown stopMinutesInput = new() { Name = "openingStopMinutes", Minimum = 0, Maximum = 120, Value = 15, Width = 78 };
    private readonly Button applyWeekdaysButton = new() { Name = "applyWeekdaysButton", Text = "Áp dụng Thứ 2 cho T3–T6" };
    private readonly Button saveOpeningHoursButton = new() { Name = "saveOpeningHoursButton", Text = "Lưu giờ mở cửa" };
    private readonly Label openingStatus = Ui.Label("Đang chờ tải lịch mở cửa.", 13, false, 28);
    private bool applyingOpeningHours;
    private bool openingHoursDirty;

    private Control CreateOpeningHoursEditor()
    {
        var specs = new (string Key, string Fallback, string Label)[]
        {
            ("ThuHai", "ThuHaiDenThuSau", "Thứ Hai"),
            ("ThuBa", "ThuHaiDenThuSau", "Thứ Ba"),
            ("ThuTu", "ThuHaiDenThuSau", "Thứ Tư"),
            ("ThuNam", "ThuHaiDenThuSau", "Thứ Năm"),
            ("ThuSau", "ThuHaiDenThuSau", "Thứ Sáu"),
            ("ThuBay", "ThuBay", "Thứ Bảy"),
            ("ChuNhat", "ChuNhat", "Chủ Nhật")
        };

        var grid = new TableLayoutPanel
        {
            ColumnCount = 5,
            RowCount = specs.Length,
            AutoSize = true,
            Dock = DockStyle.Top,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiTheme.Px(90)));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiTheme.Px(88)));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiTheme.Px(245)));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiTheme.Px(94)));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiTheme.Px(200)));

        DateTimePicker TimePicker(string name, int hour, int minute) => new()
        {
            Name = name,
            Width = UiTheme.Px(78),
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm",
            ShowUpDown = true,
            Value = DateTime.Today.AddHours(hour).AddMinutes(minute)
        };

        Label InlineLabel(string text)
        {
            var l = Ui.Label(text, 13, false, 28);
            l.AutoSize = true;
            l.Padding = new Padding(0, UiTheme.Px(4), UiTheme.Px(4), 0);
            return l;
        }

        for (int i = 0; i < specs.Length; i++)
        {
            var (key, fallback, label) = specs[i];
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, UiTheme.Px(38)));
            var dayLbl = Ui.Label(label, 13, true, 28);
            dayLbl.Dock = DockStyle.Fill;

            var openBox = new CheckBox { Name = $"openingOpen_{key}", Text = "Mở cửa", AutoSize = true, Anchor = AnchorStyles.Left };
            var mOpen = TimePicker($"openingMOpen_{key}", 7, 30);
            var mClose = TimePicker($"openingMClose_{key}", 11, 30);
            var aftBox = new CheckBox { Name = $"openingAft_{key}", Text = "Ca chiều", AutoSize = true, Anchor = AnchorStyles.Left };
            var aOpen = TimePicker($"openingAOpen_{key}", 13, 30);
            var aClose = TimePicker($"openingAClose_{key}", 17, 0);

            var morningPair = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty, Anchor = AnchorStyles.Left };
            morningPair.Controls.AddRange([InlineLabel("Sáng"), mOpen, InlineLabel("–"), mClose]);

            var afternoonPair = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty, Anchor = AnchorStyles.Left };
            afternoonPair.Controls.AddRange([aOpen, InlineLabel("–"), aClose]);

            var row = new OpeningDayRow
            {
                Key = key,
                FallbackKey = fallback,
                Label = label,
                OpenBox = openBox,
                MorningOpen = mOpen,
                MorningClose = mClose,
                AfternoonBox = aftBox,
                AfternoonOpen = aOpen,
                AfternoonClose = aClose
            };
            openingRows.Add(row);

            void SyncRow()
            {
                bool open = row.OpenBox.Checked;
                row.MorningOpen.Enabled = open;
                row.MorningClose.Enabled = open;
                row.AfternoonBox.Enabled = open;
                row.AfternoonOpen.Enabled = open && row.AfternoonBox.Checked;
                row.AfternoonClose.Enabled = open && row.AfternoonBox.Checked;
                if (!applyingOpeningHours) { openingHoursDirty = true; openingStatus.Text = "Có thay đổi giờ mở cửa chưa lưu."; }
            }

            openBox.CheckedChanged += (_, _) => SyncRow();
            aftBox.CheckedChanged += (_, _) => SyncRow();
            mOpen.ValueChanged += (_, _) => { if (!applyingOpeningHours) { openingHoursDirty = true; openingStatus.Text = "Có thay đổi giờ mở cửa chưa lưu."; } };
            mClose.ValueChanged += (_, _) => { if (!applyingOpeningHours) { openingHoursDirty = true; openingStatus.Text = "Có thay đổi giờ mở cửa chưa lưu."; } };
            aOpen.ValueChanged += (_, _) => { if (!applyingOpeningHours) { openingHoursDirty = true; openingStatus.Text = "Có thay đổi giờ mở cửa chưa lưu."; } };
            aClose.ValueChanged += (_, _) => { if (!applyingOpeningHours) { openingHoursDirty = true; openingStatus.Text = "Có thay đổi giờ mở cửa chưa lưu."; } };

            grid.Controls.Add(dayLbl, 0, i);
            grid.Controls.Add(openBox, 1, i);
            grid.Controls.Add(morningPair, 2, i);
            grid.Controls.Add(aftBox, 3, i);
            grid.Controls.Add(afternoonPair, 4, i);
        }

        stopMinutesInput.ValueChanged += (_, _) => { if (!applyingOpeningHours) { openingHoursDirty = true; openingStatus.Text = "Có thay đổi giờ mở cửa chưa lưu."; } };
        applyWeekdaysButton.Click += (_, _) => CopyMondayToWeekdays();
        saveOpeningHoursButton.Click += async (_, _) => await SaveOpeningHoursAsync();

        var stopRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        var stopLabel = Ui.Label("Ngừng nhận mượn trước giờ đóng (phút):", 13, false, 30);
        stopLabel.Width = UiTheme.Px(265);
        stopRow.Controls.AddRange([stopLabel, stopMinutesInput]);

        return Ui.Stack(
            grid,
            stopRow,
            openingStatus,
            Ui.Actions(applyWeekdaysButton, saveOpeningHoursButton));
    }

    private void CopyMondayToWeekdays()
    {
        if (openingRows.Count < 5) return;
        var mon = openingRows[0];
        for (int i = 1; i <= 4; i++)
        {
            var target = openingRows[i];
            target.OpenBox.Checked = mon.OpenBox.Checked;
            target.MorningOpen.Value = mon.MorningOpen.Value;
            target.MorningClose.Value = mon.MorningClose.Value;
            target.AfternoonBox.Checked = mon.AfternoonBox.Checked;
            target.AfternoonOpen.Value = mon.AfternoonOpen.Value;
            target.AfternoonClose.Value = mon.AfternoonClose.Value;
        }
        openingHoursDirty = true;
        openingStatus.Text = "Đã sao chép lịch Thứ Hai cho Thứ Ba đến Thứ Sáu. Bấm 'Lưu giờ mở cửa' để áp dụng.";
    }

    private void ApplyOpeningHours(JsonElement root)
    {
        applyingOpeningHours = true;
        try
        {
            if (root.TryGetProperty("Muon", out var borrow)
                && borrow.TryGetProperty("SoPhutNgungTruocDongCua", out var stopProp)
                && stopProp.TryGetInt32(out var stopVal))
            {
                stopMinutesInput.Value = Math.Clamp(stopVal, (int)stopMinutesInput.Minimum, (int)stopMinutesInput.Maximum);
            }

            if (root.TryGetProperty("ThoiGianMoCua", out var opening))
            {
                foreach (var row in openingRows)
                {
                    JsonElement slots;
                    if (!opening.TryGetProperty(row.Key, out slots) && !opening.TryGetProperty(row.FallbackKey, out slots))
                        continue;
                    var items = slots.EnumerateArray().ToArray();
                    row.OpenBox.Checked = items.Length > 0;
                    if (items.Length >= 1)
                    {
                        row.MorningOpen.Value = ParsePickerTime(items[0][0].GetString(), 7, 30);
                        row.MorningClose.Value = ParsePickerTime(items[0][1].GetString(), 11, 30);
                    }
                    row.AfternoonBox.Checked = items.Length >= 2;
                    if (items.Length >= 2)
                    {
                        row.AfternoonOpen.Value = ParsePickerTime(items[1][0].GetString(), 13, 30);
                        row.AfternoonClose.Value = ParsePickerTime(items[1][1].GetString(), 17, 0);
                    }
                }
            }
            openingHoursDirty = false;
            openingStatus.Text = "Đang áp dụng lịch mở cửa hiện tại.";
        }
        finally
        {
            applyingOpeningHours = false;
        }
    }

    private static DateTime ParsePickerTime(string? text, int fallbackHour, int fallbackMinute) =>
        TimeSpan.TryParseExact(text?.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out var parsed)
            ? DateTime.Today.Add(parsed)
            : DateTime.Today.AddHours(fallbackHour).AddMinutes(fallbackMinute);

    private async Task SaveOpeningHoursAsync()
    {
        var session = sessionContext.Current;
        if (session is null) return;
        if (string.IsNullOrEmpty(holidayRevision))
        {
            UiDialog.Show(this, "Chưa tải được cấu hình từ máy chủ. Hãy tải lại trước khi lưu.", "Giờ mở cửa", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var days = openingRows.Select(r => new OpeningHoursDayUpdate(
            r.Key,
            r.OpenBox.Checked,
            r.MorningOpen.Value.ToString("HH:mm", CultureInfo.InvariantCulture),
            r.MorningClose.Value.ToString("HH:mm", CultureInfo.InvariantCulture),
            r.AfternoonBox.Checked,
            r.AfternoonOpen.Value.ToString("HH:mm", CultureInfo.InvariantCulture),
            r.AfternoonClose.Value.ToString("HH:mm", CultureInfo.InvariantCulture))).ToArray();

        openingHoursContent.Enabled = false;
        holidayContent.Enabled = false;
        saveHolidayButton.Enabled = false;
        try
        {
            var updated = await service.SaveOpeningHoursAsync(
                session.SessionId,
                new OpeningHoursUpdate(days, (int)stopMinutesInput.Value, holidayRevision));
            openingHoursDirty = false;
            ApplyConfiguration(updated);
            UiDialog.Show(this, "Đã lưu thời gian mở cửa và đóng cửa các ngày trong tuần thành công.", "Giờ mở cửa", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            UiDialog.Show(this, exception.Message, "Không lưu được giờ mở cửa", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (!openingHoursContent.IsDisposed) openingHoursContent.Enabled = true;
            if (!holidayContent.IsDisposed) holidayContent.Enabled = true;
            if (!saveHolidayButton.IsDisposed) saveHolidayButton.Enabled = true;
        }
    }
}
