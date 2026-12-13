using ThuVienDAU.Models;

namespace ThuVienDAU.Circulation.VP01;

public sealed partial class ViolationCalcForm : StyledForm
{
    private readonly ViolationService service;
    private readonly TextBox keyword = new() { Width = 200, PlaceholderText = "Mã trường / số ĐKCB" };
    private readonly DataGridView grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AllowUserToAddRows = false };
    private readonly Label selectedSummary = new() { AutoSize = true, Text = "Chưa chọn khoản vi phạm." };
    private readonly ComboBox method = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly NumericUpDown price = new() { Maximum = 499999999999m, Width = 150, ThousandsSeparator = true };
    private readonly NumericUpDown amount = new() { Maximum = 999999999999m, Width = 150, ThousandsSeparator = true };
    private readonly TextBox basis = new() { Width = 350, PlaceholderText = "Căn cứ/chi tiết quyết định xử lý" };
    private readonly Button save = new() { Text = "Xác nhận", AutoSize = true };
    private readonly ThuVienDAU.Presentation.UiGridPager pager;
    private int _uiStep = 1;

    private ViolationCandidate? SelectedCandidate => grid.CurrentRow?.DataBoundItem as ViolationCandidate;
    private string SelectedSettlementMethod => method.SelectedIndex == 1 ? "DEN_SACH" : "DEN_TIEN";

    public ViolationCalcForm(SessionInfo session)
    {
        service = new(session); Text = "VP-01 · Quá hạn và bồi thường"; Size = new(1250, 650);
        pager = ThuVienDAU.Presentation.UiGridPager.Attach(grid, 280);
        ConfigureRefresh(() => LoadRows(keepPage: true, resetStep: true), () => _uiStep == 2 || (SelectedCandidate is { } selected &&
            (basis.Text != selected.CalculationNote || price.Value != 0 || amount.Value != 0 || method.SelectedIndex > 0)));
        var search = new Button { Text = "Tìm kiếm", AutoSize = true }; var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 45 }; top.Controls.AddRange(new Control[] { keyword, search });
        method.Items.AddRange(new object[] { "Đền tiền (theo hệ số giá bìa)", "Đền sách thay thế (thu phí kỹ thuật)" }); method.SelectedIndex = 0;
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 120, AutoScroll = true };
        bottom.Controls.AddRange(new Control[] { selectedSummary, new Label { Text = "Hình thức bồi thường:", AutoSize = true }, method, new Label { Text = "Giá tương đương:", AutoSize = true }, price, new Label { Text = "Chi phí hỏng trang:", AutoSize = true }, amount, basis, save });
        Controls.Add(grid); Controls.Add(top); Controls.Add(bottom);
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells;
        grid.DataBindingComplete += (_, _) =>
        {
            var names = new Dictionary<string, string> { ["DetailId"] = "Mã khoản mượn", ["ReaderCode"] = "Mã trường", ["ReaderName"] = "Bạn đọc", ["ReaderType"] = "Đối tượng", ["RegistrationNumber"] = "Số ĐKCB", ["TitleName"] = "Nhan đề", ["DueDate"] = "Hạn trả", ["RenewCount"] = "Số lần gia hạn", ["CanRenew"] = "Đủ điều kiện", ["BlockReason"] = "Điều kiện/lý do", ["ViolationType"] = "Loại vi phạm", ["BookPrice"] = "Giá bìa", ["HasBookPrice"] = "Có giá bìa", ["ReturnedAt"] = "Ngày trả/báo mất", ["ChargeableDays"] = "Ngày tính phạt", ["SuggestedAmount"] = "Số tiền dự kiến", ["CalculationNote"] = "Căn cứ tính", ["DetailStatus"] = "Trạng thái", ["RawOverdueDays"] = "Ngày trễ thô", ["HolidayDaysExcluded"] = "Ngày lễ/Tết loại trừ", ["IsCalendarFinalized"] = "Đã chốt lịch miễn phạt" };
            foreach (DataGridViewColumn column in grid.Columns) { if (names.TryGetValue(column.DataPropertyName, out var text)) column.HeaderText = text; if (column.DataPropertyName is "LoanId" or "ReaderId" or "TitleId" or "Barcode") column.Visible = false; }
        };
        price.Enabled = amount.Enabled = session.Role is "THU_THU" or "QUAN_LY_THU_VIEN";
        grid.SelectionChanged += (_, _) => ApplySelectedCandidate();
        grid.CurrentCellChanged += (_, _) => ApplySelectedCandidate();
        search.Click += async (_, _) => await LoadRows(resetStep: true);
        keyword.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await LoadRows(resetStep: true); } };
        Shown += async (_, _) => await LoadRows(resetStep: true);
        save.Click += async (_, _) =>
        {
            if (SelectedCandidate is not { } item)
            {
                UiDialog.Show(this, "Vui lòng chọn khoản vi phạm ở bước 1.", "Lập vi phạm", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                RequestStep(1);
                return;
            }
            if (item.ViolationType == "MAT_SACH" && SelectedSettlementMethod == "DEN_SACH" && UiDialog.Show(this, "Xác nhận thư viện đã nhận sách thay thế và thu thêm 20.000đ phí kỹ thuật?", "Đền sách", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            save.Enabled = false;
            try
            {
                var result = await service.CreateViolationAsync(new()
                {
                    DetailId = item.DetailId,
                    ViolationType = item.ViolationType,
                    Description = basis.Text,
                    SettlementMethod = SelectedSettlementMethod,
                    AssessedEquivalentPrice = price.Value > 0 ? price.Value : null,
                    Amount = amount.Value
                });
                UiDialog.Show(this, $"Đã lập biên bản vi phạm #{result.ViolationId} ({result.Amount:N0}đ) thành công.\nQuyền mượn giữ nguyên; khoản nợ chưa trả vẫn chặn mượn tiếp.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                if (result.ViolationType == "THONG_BAO_DON_VI") await service.PreviewAsync(this, "NOTICE", result.ViolationId);
                await LoadRows(keepPage: true, resetStep: true);
            }
            catch (Exception ex) { UiDialog.Show(this, ex.Message, "Xác nhận lập vi phạm", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { if (!IsDisposed) save.Enabled = SelectedCandidate is not null; }
        };
    }

    private void ApplySelectedCandidate()
    {
        if (SelectedCandidate is { } c)
        {
            selectedSummary.Text = $"Bạn đọc: {c.ReaderName} ({c.ReaderCode}) · Số ĐKCB: {(string.IsNullOrWhiteSpace(c.RegistrationNumber) ? c.Barcode : c.RegistrationNumber)} · {c.TitleName}\nLoại: {c.ViolationType} · Trạng thái: {c.DetailStatus} · Dự kiến: {c.SuggestedAmount:N0} đ";
            if (_uiStep == 1)
            {
                basis.Text = c.CalculationNote;
                method.SelectedIndex = 0;
                price.Value = 0;
                amount.Value = 0;
            }
        }
        else
        {
            selectedSummary.Text = "Chưa chọn khoản vi phạm.";
        }
        save.Enabled = SelectedCandidate is not null;
        SelectionStateChanged?.Invoke();
    }

    private async Task LoadRows(bool keepPage = false, bool resetStep = false)
    {
        try
        {
            var items = await service.GetPendingCandidatesAsync(keyword.Text);
            pager.SetItems(items, resetPage: !keepPage);
            if (items.Count == 0 || resetStep)
            {
                basis.Clear();
                method.SelectedIndex = 0;
                price.Value = 0;
                amount.Value = 0;
                selectedSummary.Text = "Chưa chọn khoản vi phạm.";
            }
            if (resetStep)
            {
                _uiStep = 1;
                StepChanged?.Invoke(1);
            }
            save.Enabled = SelectedCandidate is not null;
            SelectionStateChanged?.Invoke();
        }
        catch (Exception ex) { UiDialog.Show(this, ex.Message, "Căn cứ vi phạm"); }
    }
}
