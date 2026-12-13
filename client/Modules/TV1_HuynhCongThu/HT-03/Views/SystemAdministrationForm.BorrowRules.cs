using System.Text.Json;
using ThuVienDAU.Models;

namespace ThuVienDAU.Forms;

public sealed partial class SystemAdministrationForm
{
    private Control borrowRulesContent = null!;
    private readonly NumericUpDown ruleSvMaxBooks = new() { Name = "ruleSvMaxBooks", Minimum = 1, Maximum = 20, Value = 2 };
    private readonly NumericUpDown ruleSvLoanDays = new() { Name = "ruleSvLoanDays", Minimum = 1, Maximum = 90, Value = 10 };
    private readonly NumericUpDown ruleSvDailyFine = new() { Name = "ruleSvDailyFine", Minimum = 0, Maximum = 500000, Increment = 500, ThousandsSeparator = true, Value = 2000 };
    private readonly NumericUpDown ruleCbMaxBooks = new() { Name = "ruleCbMaxBooks", Minimum = 1, Maximum = 30, Value = 3 };
    private readonly NumericUpDown ruleCbLoanDays = new() { Name = "ruleCbLoanDays", Minimum = 1, Maximum = 180, Value = 15 };
    private readonly NumericUpDown ruleCbDailyFine = new() { Name = "ruleCbDailyFine", Minimum = 0, Maximum = 500000, Increment = 500, ThousandsSeparator = true, Value = 0 };
    private readonly NumericUpDown ruleStudyDefaultMonths = new() { Name = "ruleStudyDefaultMonths", Minimum = 1, Maximum = 12, Value = 4 };
    private readonly NumericUpDown ruleStudyMaxMonths = new() { Name = "ruleStudyMaxMonths", Minimum = 1, Maximum = 12, Value = 5 };
    private readonly NumericUpDown ruleRenewNormalDays = new() { Name = "ruleRenewNormalDays", Minimum = 1, Maximum = 90, Value = 10 };
    private readonly NumericUpDown ruleRenewStudyMonths = new() { Name = "ruleRenewStudyMonths", Minimum = 1, Maximum = 12, Value = 5 };
    private readonly CheckBox ruleRequireNoOtherRequest = new() { Name = "ruleRequireNoOtherRequest", Text = "Chỉ gia hạn khi không có bạn đọc khác đang đặt/yêu cầu", AutoSize = true, Checked = true };
    private readonly NumericUpDown ruleMinSuspensionDays = new() { Name = "ruleMinSuspensionDays", Minimum = 1, Maximum = 365, Value = 7 };
    private readonly NumericUpDown ruleMaxSuspensionDays = new() { Name = "ruleMaxSuspensionDays", Minimum = 1, Maximum = 365, Value = 28 };
    private readonly NumericUpDown ruleLostMultiplier = new() { Name = "ruleLostMultiplier", Minimum = 1, Maximum = 10, Value = 2 };
    private readonly NumericUpDown ruleTechFee = new() { Name = "ruleTechFee", Minimum = 0, Maximum = 1000000, Increment = 1000, ThousandsSeparator = true, Value = 20000 };
    private readonly Button saveBorrowRulesButton = new() { Name = "saveBorrowRulesButton", Text = "Lưu quy tắc mượn" };
    private readonly Label borrowRulesStatus = Ui.Label("Đang chờ tải quy tắc mượn.", 13, false, 28);
    private bool applyingBorrowRules;
    private bool borrowRulesDirty;

    private Control CreateBorrowRulesEditor()
    {
        var grid = new TableLayoutPanel
        {
            ColumnCount = 4,
            RowCount = 8,
            AutoSize = true,
            Dock = DockStyle.Top,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiTheme.Px(215)));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiTheme.Px(125)));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiTheme.Px(215)));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiTheme.Px(125)));

        Label RowLabel(string text)
        {
            var l = Ui.Label(text, 13, false, 28);
            l.Dock = DockStyle.Fill;
            return l;
        }

        void MarkDirty()
        {
            if (applyingBorrowRules) return;
            borrowRulesDirty = true;
            borrowRulesStatus.Text = "Có thay đổi quy tắc mượn chưa lưu.";
        }

        foreach (var num in new[]
        {
            ruleSvMaxBooks, ruleSvLoanDays, ruleSvDailyFine,
            ruleCbMaxBooks, ruleCbLoanDays, ruleCbDailyFine,
            ruleStudyDefaultMonths, ruleStudyMaxMonths,
            ruleRenewNormalDays, ruleRenewStudyMonths,
            ruleMinSuspensionDays, ruleMaxSuspensionDays,
            ruleLostMultiplier, ruleTechFee
        })
        {
            num.Width = UiTheme.Px(104);
            num.Anchor = AnchorStyles.Left;
            num.Margin = new Padding(0, UiTheme.Px(3), UiTheme.Px(8), UiTheme.Px(3));
            num.ValueChanged += (_, _) => MarkDirty();
        }
        ruleRequireNoOtherRequest.CheckedChanged += (_, _) => MarkDirty();

        for (int r = 0; r < 8; r++)
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, UiTheme.Px(36)));

        grid.Controls.Add(RowLabel("SV: Đầu sách tối đa"), 0, 0);
        grid.Controls.Add(ruleSvMaxBooks, 1, 0);
        grid.Controls.Add(RowLabel("SV: Số ngày mượn"), 2, 0);
        grid.Controls.Add(ruleSvLoanDays, 3, 0);

        grid.Controls.Add(RowLabel("SV: Phạt / ngày (đ)"), 0, 1);
        grid.Controls.Add(ruleSvDailyFine, 1, 1);
        grid.Controls.Add(RowLabel("CB/GV: Đầu sách tối đa"), 2, 1);
        grid.Controls.Add(ruleCbMaxBooks, 3, 1);

        grid.Controls.Add(RowLabel("CB/GV: Số ngày mượn"), 0, 2);
        grid.Controls.Add(ruleCbLoanDays, 1, 2);
        grid.Controls.Add(RowLabel("CB/GV: Phạt / ngày (đ)"), 2, 2);
        grid.Controls.Add(ruleCbDailyFine, 3, 2);

        grid.Controls.Add(RowLabel("Học/NC mặc định (tháng)"), 0, 3);
        grid.Controls.Add(ruleStudyDefaultMonths, 1, 3);
        grid.Controls.Add(RowLabel("Học/NC tối đa (tháng)"), 2, 3);
        grid.Controls.Add(ruleStudyMaxMonths, 3, 3);

        grid.Controls.Add(RowLabel("Gia hạn thường (ngày)"), 0, 4);
        grid.Controls.Add(ruleRenewNormalDays, 1, 4);
        grid.Controls.Add(RowLabel("Gia hạn học/NC (tháng)"), 2, 4);
        grid.Controls.Add(ruleRenewStudyMonths, 3, 4);

        grid.Controls.Add(RowLabel("Đình chỉ tối thiểu (ngày)"), 0, 5);
        grid.Controls.Add(ruleMinSuspensionDays, 1, 5);
        grid.Controls.Add(RowLabel("Đình chỉ tối đa (ngày)"), 2, 5);
        grid.Controls.Add(ruleMaxSuspensionDays, 3, 5);

        grid.Controls.Add(RowLabel("Đền mất: hệ số giá"), 0, 6);
        grid.Controls.Add(ruleLostMultiplier, 1, 6);
        grid.Controls.Add(RowLabel("Phí kỹ thuật (đ)"), 2, 6);
        grid.Controls.Add(ruleTechFee, 3, 6);

        ruleRequireNoOtherRequest.Anchor = AnchorStyles.Left;
        grid.Controls.Add(ruleRequireNoOtherRequest, 0, 7);
        grid.SetColumnSpan(ruleRequireNoOtherRequest, 4);

        saveBorrowRulesButton.Click += async (_, _) => await SaveBorrowRulesAsync();

        return Ui.Stack(
            grid,
            borrowRulesStatus,
            Ui.Actions(saveBorrowRulesButton));
    }

    private void ApplyBorrowRules(JsonElement root)
    {
        applyingBorrowRules = true;
        try
        {
            static void SetInt(JsonElement parent, string key, NumericUpDown target)
            {
                if (parent.ValueKind == JsonValueKind.Object
                    && parent.TryGetProperty(key, out var prop)
                    && prop.TryGetInt32(out var val))
                {
                    target.Value = Math.Clamp(val, (int)target.Minimum, (int)target.Maximum);
                }
            }

            if (root.TryGetProperty("Muon", out var borrow))
            {
                if (borrow.TryGetProperty("SinhVien", out var sv))
                {
                    SetInt(sv, "SoDauSachToiDa", ruleSvMaxBooks);
                    SetInt(sv, "SoNgayMuon", ruleSvLoanDays);
                    SetInt(sv, "MucPhatNgay", ruleSvDailyFine);
                }
                if (borrow.TryGetProperty("CanBoGiangVien", out var cb))
                {
                    SetInt(cb, "SoDauSachToiDa", ruleCbMaxBooks);
                    SetInt(cb, "SoNgayMuon", ruleCbLoanDays);
                    SetInt(cb, "MucPhatNgay", ruleCbDailyFine);
                }
                if (borrow.TryGetProperty("HocTapNghienCuu", out var study))
                {
                    SetInt(study, "ThoiHanMacDinhThang", ruleStudyDefaultMonths);
                    SetInt(study, "ThoiHanToiDaThang", ruleStudyMaxMonths);
                }
            }
            if (root.TryGetProperty("GiaHan", out var renew))
            {
                SetInt(renew, "ToiDaNgayMuonThuong", ruleRenewNormalDays);
                SetInt(renew, "ToiDaThangMuonHoc", ruleRenewStudyMonths);
                if (renew.TryGetProperty("XacNhanKhongCoNguoiKhacDangKy", out var reqProp)
                    && (reqProp.ValueKind == JsonValueKind.True || reqProp.ValueKind == JsonValueKind.False))
                {
                    ruleRequireNoOtherRequest.Checked = reqProp.GetBoolean();
                }
            }
            if (root.TryGetProperty("DinhChiSinhVien", out var suspension))
            {
                SetInt(suspension, "SoNgayToiThieu", ruleMinSuspensionDays);
                SetInt(suspension, "SoNgayToiDa", ruleMaxSuspensionDays);
            }
            if (root.TryGetProperty("BoiThuong", out var compensation))
            {
                SetInt(compensation, "HeSoGiaBia", ruleLostMultiplier);
                SetInt(compensation, "PhiKyThuatDenSach", ruleTechFee);
            }
            borrowRulesDirty = false;
            borrowRulesStatus.Text = "Đang áp dụng quy tắc mượn hiện tại (gia hạn không giới hạn số lần).";
        }
        finally
        {
            applyingBorrowRules = false;
        }
    }

    private async Task SaveBorrowRulesAsync()
    {
        var session = sessionContext.Current;
        if (session is null) return;
        if (string.IsNullOrEmpty(holidayRevision))
        {
            UiDialog.Show(this, "Chưa tải được cấu hình từ máy chủ. Hãy tải lại trước khi lưu.", "Quy tắc mượn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var request = new BorrowRulesUpdate(
            (int)ruleSvMaxBooks.Value,
            (int)ruleSvLoanDays.Value,
            (int)ruleSvDailyFine.Value,
            (int)ruleCbMaxBooks.Value,
            (int)ruleCbLoanDays.Value,
            (int)ruleCbDailyFine.Value,
            (int)ruleStudyDefaultMonths.Value,
            (int)ruleStudyMaxMonths.Value,
            (int)ruleRenewNormalDays.Value,
            (int)ruleRenewStudyMonths.Value,
            ruleRequireNoOtherRequest.Checked,
            (int)ruleMinSuspensionDays.Value,
            (int)ruleMaxSuspensionDays.Value,
            (int)ruleLostMultiplier.Value,
            (int)ruleTechFee.Value,
            holidayRevision);

        borrowRulesContent.Enabled = false;
        openingHoursContent.Enabled = false;
        holidayContent.Enabled = false;
        saveHolidayButton.Enabled = false;
        try
        {
            var updated = await service.SaveBorrowRulesAsync(session.SessionId, request);
            borrowRulesDirty = false;
            ApplyConfiguration(updated);
            UiDialog.Show(this, "Đã lưu quy tắc mượn, gia hạn, đình chỉ và bồi thường thành công.", "Quy tắc mượn", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            UiDialog.Show(this, exception.Message, "Không lưu được quy tắc mượn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (!borrowRulesContent.IsDisposed) borrowRulesContent.Enabled = true;
            if (!openingHoursContent.IsDisposed) openingHoursContent.Enabled = true;
            if (!holidayContent.IsDisposed) holidayContent.Enabled = true;
            if (!saveHolidayButton.IsDisposed) saveHolidayButton.Enabled = true;
        }
    }
}
