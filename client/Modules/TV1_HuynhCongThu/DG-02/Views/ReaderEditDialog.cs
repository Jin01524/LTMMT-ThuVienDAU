using ThuVienDAU.Models;
using ThuVienDAU.Services;

namespace ThuVienDAU.Forms;

internal sealed class ReaderEditDialog : StyledForm
{
    private sealed record OptionItem<T>(T Value, string Label)
    {
        public override string ToString() => Label;
    }

    private readonly ReaderProfile reader;
    private readonly ReaderFormOptions options;
    private readonly ReaderDirectoryService readerService;
    private readonly string sessionId;

    private readonly TextBox schoolIdBox = new() { ReadOnly = true };
    private readonly TextBox nameBox = new() { MaxLength = 200 };
    private readonly ComboBox typeBox = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox statusBox = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox facultyBox = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox majorBox = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox borrowBox = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox borrowInfoBox = new() { ReadOnly = true };
    private readonly CheckBox suspendTimedCheckBox = new() { Name = "dialogSuspendTimedCheck", Text = "Đình chỉ có thời hạn (ngày)", AutoSize = true };
    private readonly NumericUpDown suspensionDaysBox = new() { Name = "dialogSuspensionDaysBox" };
    private readonly TextBox reasonBox = new() { MaxLength = 300, PlaceholderText = "Bắt buộc khi khóa hoặc thay đổi quyền mượn" };
    private readonly Button cancelButton;
    private readonly Button confirmButton;

    public ReaderProfile? UpdatedReader { get; private set; }

    public ReaderEditDialog(ReaderProfile reader, ReaderFormOptions options, ReaderDirectoryService readerService, string sessionId)
    {
        this.reader = reader;
        this.options = options;
        this.readerService = readerService;
        this.sessionId = sessionId;

        Text = "Cập nhật độc giả & quyền mượn";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Padding = UiTheme.Insets(16);
        ClientSize = UiTheme.Size(760, 790);

        schoolIdBox.Name = "dialogSchoolIdBox";
        schoolIdBox.TabStop = false;
        nameBox.Name = "dialogNameBox";
        typeBox.Name = "dialogTypeBox";
        statusBox.Name = "dialogStatusBox";
        facultyBox.Name = "dialogFacultyBox";
        majorBox.Name = "dialogMajorBox";
        borrowBox.Name = "dialogBorrowBox";
        reasonBox.Name = "dialogReasonBox";

        cancelButton = Ui.Button("Hủy", () => { DialogResult = DialogResult.Cancel; Close(); });
        cancelButton.Name = "dialogCancelButton";
        confirmButton = Ui.AsyncButton("Xác nhận", SaveAsync, primary: true);
        confirmButton.Name = "dialogConfirmButton";
        AcceptButton = confirmButton;
        CancelButton = cancelButton;

        LoadFields();

        var basicCard = Ui.Card("Thông tin cơ bản", Ui.Stack(
            new UiColumns(Ui.Field("Mã trường", schoolIdBox), Ui.Field("Họ tên *", nameBox)) { StackBelow = 420 },
            new UiColumns(Ui.Field("Đối tượng *", typeBox), Ui.Field("Trạng thái hồ sơ *", statusBox)) { StackBelow = 420 },
            new UiColumns(Ui.Field("Khoa", facultyBox), Ui.Field("Ngành đào tạo", majorBox)) { StackBelow = 420 }));

        var borrowCard = Ui.Card("Trạng thái mượn", Ui.Stack(
            new UiColumns(Ui.Field("Quyền mượn *", borrowBox), Ui.Field("Tình trạng mượn / vi phạm", borrowInfoBox)) { StackBelow = 420 },
            new UiColumns(Ui.Field("Chế độ đình chỉ", suspendTimedCheckBox), Ui.Field($"Số ngày đình chỉ ({Math.Max(1, options.MinSuspensionDays)}–{Math.Max(Math.Max(1, options.MinSuspensionDays), options.MaxSuspensionDays)} ngày)", suspensionDaysBox)) { StackBelow = 420 },
            Ui.Field("Lý do khóa / mở quyền", reasonBox)));

        var stack = Ui.Stack(basicCard, borrowCard);
        stack.Gap = 12;
        Ui.Page(this, "", stack, Ui.Footer("", cancelButton, confirmButton));
        Shown += (_, _) => { borrowBox.Focus(); };
    }

    private void LoadFields()
    {
        schoolIdBox.Text = reader.SchoolId;
        nameBox.Text = reader.Name;
        var blockedNote = reader.BorrowBlockedUntil.HasValue
            ? $" · Đình chỉ đến {reader.BorrowBlockedUntil.Value:dd/MM/yyyy}"
            : "";
        borrowInfoBox.Text = $"{reader.ActiveLoans} đang mượn · {reader.UnresolvedFines} vi phạm chưa xử lý{blockedNote}";
        reasonBox.Text = reader.BorrowBlockReason ?? "";

        var minDays = Math.Max(1, options.MinSuspensionDays);
        var maxDays = Math.Max(minDays, options.MaxSuspensionDays);
        suspensionDaysBox.Minimum = minDays;
        suspensionDaysBox.Maximum = maxDays;
        var initialDays = reader.BorrowBlockedUntil.HasValue
            ? Math.Clamp((int)Math.Ceiling((reader.BorrowBlockedUntil.Value.Date - DateTime.Today).TotalDays), minDays, maxDays)
            : minDays;
        suspensionDaysBox.Value = initialDays;
        suspendTimedCheckBox.Checked = !reader.CanBorrow && reader.BorrowBlockedUntil.HasValue;

        typeBox.Items.AddRange(
        [
            new OptionItem<string>("SINH_VIEN", UiText.Display("SINH_VIEN")),
            new OptionItem<string>("CAN_BO", UiText.Display("CAN_BO")),
            new OptionItem<string>("GIANG_VIEN", UiText.Display("GIANG_VIEN")),
            new OptionItem<string>("TRO_GIANG", UiText.Display("TRO_GIANG")),
            new OptionItem<string>("CNV", UiText.Display("CNV"))
        ]);
        SelectOption(typeBox, reader.ReaderType);

        statusBox.Items.AddRange(
        [
            new OptionItem<string>("HOAT_DONG", UiText.Display("HOAT_DONG")),
            new OptionItem<string>("NGUNG_HOAT_DONG", UiText.Display("NGUNG_HOAT_DONG"))
        ]);
        SelectOption(statusBox, reader.ProfileStatus);

        facultyBox.Items.Add(new OptionItem<int?>(null, "(Chưa chọn)"));
        foreach (var f in options.Faculties)
            facultyBox.Items.Add(new OptionItem<int?>(f.FacultyId, f.Name));

        var matchedMajor = string.IsNullOrWhiteSpace(reader.Major)
            ? null
            : options.Majors.FirstOrDefault(m => string.Equals(m.Name, reader.Major, StringComparison.OrdinalIgnoreCase));
        var matchedFacultyId = string.IsNullOrWhiteSpace(reader.Faculty)
            ? matchedMajor?.FacultyId
            : options.Faculties.FirstOrDefault(f => string.Equals(f.Name, reader.Faculty, StringComparison.OrdinalIgnoreCase))?.FacultyId
              ?? matchedMajor?.FacultyId;

        SelectOption(facultyBox, matchedFacultyId);
        PopulateMajors(matchedMajor?.Code);

        borrowBox.Items.AddRange(
        [
            new OptionItem<bool>(true, "Được phép mượn"),
            new OptionItem<bool>(false, "Khóa quyền mượn")
        ]);
        SelectOption(borrowBox, reader.CanBorrow);

        typeBox.SelectedIndexChanged += (_, _) => PopulateMajors(SelectedValue<string?>(majorBox));
        facultyBox.SelectedIndexChanged += (_, _) => PopulateMajors(SelectedValue<string?>(majorBox));
        borrowBox.SelectedIndexChanged += (_, _) => SyncSuspensionControls();
        suspendTimedCheckBox.CheckedChanged += (_, _) => SyncSuspensionControls();
        SyncSuspensionControls();
    }

    private void SyncSuspensionControls()
    {
        var locking = !SelectedValue<bool>(borrowBox);
        suspendTimedCheckBox.Enabled = locking;
        if (!locking) suspendTimedCheckBox.Checked = false;
        suspensionDaysBox.Enabled = locking && suspendTimedCheckBox.Checked;
    }

    private void PopulateMajors(string? preferredMajorCode)
    {
        var isStudent = SelectedValue<string>(typeBox) == "SINH_VIEN";
        var selectedFacultyId = SelectedValue<int?>(facultyBox);
        majorBox.Items.Clear();
        majorBox.Items.Add(new OptionItem<string?>(null, "(Không chọn)"));

        var filtered = isStudent
            ? (selectedFacultyId.HasValue
                ? options.Majors.Where(m => m.FacultyId == selectedFacultyId.Value)
                : options.Majors)
            : Array.Empty<ReaderMajorOption>();

        foreach (var m in filtered)
            majorBox.Items.Add(new OptionItem<string?>(m.Code, m.Name));

        majorBox.Enabled = isStudent;
        SelectOption(majorBox, isStudent ? preferredMajorCode : null);
        if (majorBox.SelectedIndex < 0) majorBox.SelectedIndex = 0;
    }

    private static T SelectedValue<T>(ComboBox box)
        => box.SelectedItem is OptionItem<T> item ? item.Value : default!;

    private static void SelectOption<T>(ComboBox box, T value)
    {
        for (var i = 0; i < box.Items.Count; i++)
        {
            if (box.Items[i] is OptionItem<T> item && EqualityComparer<T>.Default.Equals(item.Value, value))
            {
                box.SelectedIndex = i;
                return;
            }
        }
        if (box.Items.Count > 0) box.SelectedIndex = 0;
    }

    private async Task SaveAsync()
    {
        var name = nameBox.Text.Trim();
        if (name.Length is < 1 or > 200)
        {
            UiDialog.Show(this, "Họ tên bắt buộc và tối đa 200 ký tự.", "Cập nhật độc giả", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var canBorrow = SelectedValue<bool>(borrowBox);
        var reason = reasonBox.Text.Trim();
        if ((!canBorrow || canBorrow != reader.CanBorrow) && reason.Length == 0)
        {
            UiDialog.Show(this, "Phải nhập lý do khi khóa hoặc thay đổi quyền mượn.", "Quyền mượn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (reason.Length > 300)
        {
            UiDialog.Show(this, "Lý do tối đa 300 ký tự.", "Quyền mượn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        cancelButton.Enabled = false;
        UseWaitCursor = true;
        try
        {
            var readerType = SelectedValue<string>(typeBox);
            var facultyId = SelectedValue<int?>(facultyBox);
            var majorCode = readerType == "SINH_VIEN" ? SelectedValue<string?>(majorBox) : null;
            var status = SelectedValue<string>(statusBox);

            var suspensionDays = !canBorrow && suspendTimedCheckBox.Checked ? (int?)Convert.ToInt32(suspensionDaysBox.Value) : null;

            UpdatedReader = await readerService.UpdateReaderAsync(sessionId, new ReaderUpdateCommand(
                reader.ReaderId, name, readerType, facultyId, majorCode, status, canBorrow, reason, suspensionDays));
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception exception)
        {
            UiDialog.Show(this, exception.Message, "Không cập nhật được hồ sơ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (!IsDisposed)
            {
                UseWaitCursor = false;
                cancelButton.Enabled = true;
            }
        }
    }
}
