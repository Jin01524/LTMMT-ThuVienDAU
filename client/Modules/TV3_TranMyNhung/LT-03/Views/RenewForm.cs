using ThuVienDAU.Models;

namespace ThuVienDAU.Circulation.LT03;

public sealed partial class RenewForm : StyledForm
{
    private readonly RenewService service;
    private readonly TextBox keyword = new() { Width = 200, PlaceholderText = "Mã trường / số ĐKCB" };
    private readonly DataGridView grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AllowUserToAddRows = false };
    private readonly DateTimePicker newDue = new() { Format = DateTimePickerFormat.Short, Width = 115 };
    private readonly TextBox reason = new() { Width = 250, PlaceholderText = "Căn cứ gia hạn" };
    private readonly CheckBox confirmed = new() { Text = "Đã xác nhận không có bạn đọc khác đăng ký mượn", AutoSize = true };
    private readonly Button save = new() { Text = "Xác nhận gia hạn", AutoSize = true };
    private readonly Label limitHint = new() { Name = "limitHint", Text = "Chọn một khoản mượn để xem giới hạn gia hạn (không giới hạn số lần).", AutoSize = true };
    private readonly ThuVienDAU.Presentation.UiGridPager pager;
    public RenewForm(SessionInfo session)
    {
        service = new(session); Text = "LT-03 · Gia hạn tại quầy"; Size = new(1150, 600);
        pager = ThuVienDAU.Presentation.UiGridPager.Attach(grid, 270);
        ConfigureRefresh(() => LoadRows(keepPage: true), () => confirmed.Checked || grid.CurrentRow?.DataBoundItem is RenewableLoanItem selected && newDue.Value.Date != selected.DueDate.Date.AddDays(1));
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 45 }; var search = new Button { Text = "Tìm kiếm", AutoSize = true }; top.Controls.AddRange(new Control[] { keyword, search });
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 85, AutoScroll = true };
        bottom.Controls.AddRange(new Control[] { new Label { Text = "Hạn trả mới:", AutoSize = true }, newDue, reason, confirmed, save, limitHint });
        Controls.Add(grid); Controls.Add(top); Controls.Add(bottom);
        grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells;
        grid.DataBindingComplete += (_,_) => {
            var names = new Dictionary<string,string> { ["DetailId"]="Mã khoản mượn",["ReaderCode"]="Mã trường",["ReaderName"]="Bạn đọc",["ReaderType"]="Đối tượng",["RegistrationNumber"]="Số ĐKCB",["TitleName"]="Nhan đề",["DueDate"]="Hạn trả",["RenewCount"]="Số lần gia hạn",["BorrowPurposeLabel"]="Mục đích mượn",["MaxNewDueDate"]="Gia hạn tối đa đến",["CanRenew"]="Đủ điều kiện",["HasReservation"]="Bị đặt trước",["ReservationSummary"]="Chi tiết đặt trước",["BlockReason"]="Điều kiện/lý do",["ViolationType"]="Loại vi phạm",["BookPrice"]="Giá bìa",["HasBookPrice"]="Có giá bìa",["ReturnedAt"]="Ngày trả/báo mất",["ChargeableDays"]="Ngày tính phạt",["SuggestedAmount"]="Số tiền dự kiến",["CalculationNote"]="Căn cứ tính",["DetailStatus"]="Trạng thái",["RawOverdueDays"]="Ngày trễ thô",["HolidayDaysExcluded"]="Ngày lễ/Tết loại trừ",["IsCalendarFinalized"]="Đã chốt lịch miễn phạt" };
            foreach(DataGridViewColumn column in grid.Columns) { if(names.TryGetValue(column.DataPropertyName,out var text))column.HeaderText=text; if(column.DataPropertyName is "LoanId" or "ReaderId" or "TitleId" or "Barcode" or "BorrowPurpose")column.Visible=false; }
        };
        search.Click += async (_, _) => await LoadRows();
        Shown += async (_, _) => await LoadRows();
        grid.SelectionChanged += (_, _) => { if (grid.CurrentRow?.DataBoundItem is RenewableLoanItem item) { newDue.Value = item.DueDate.Date.AddDays(1); confirmed.Checked = false; save.Enabled = item.CanRenew; limitHint.Text = item.CanRenew ? $"Mục đích: {item.BorrowPurposeLabel} · Đã gia hạn: {item.RenewCount} lần (không giới hạn) · Gia hạn tối đa đến: {item.MaxNewDueDate:dd/MM/yyyy}." : $"Không thể gia hạn: {item.BlockReason}"; } else { save.Enabled = false; } };
        save.Click += async (_, _) =>
        {
            if (grid.CurrentRow?.DataBoundItem is not RenewableLoanItem item) return;
            save.Enabled = false;
            try { var result = await service.RenewAsync(new(item.DetailId, newDue.Value.Date, confirmed.Checked, reason.Text)); UiDialog.Show(this, $"Đã gia hạn thành công đến ngày {result.NewDueDate:dd/MM/yyyy}.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information); reason.Clear(); confirmed.Checked = false; await LoadRows(keepPage: true); }
            catch (Exception ex) { UiDialog.Show(this, ex.Message, "Gia hạn", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { save.Enabled = true; }
        };
    }
    private async Task LoadRows(bool keepPage = false)
    {
        try { pager.SetItems(await service.GetActiveLoansAsync(keyword.Text), resetPage: !keepPage); }
        catch (Exception ex) { UiDialog.Show(this, ex.Message, "Tải khoản mượn"); }
    }
}
