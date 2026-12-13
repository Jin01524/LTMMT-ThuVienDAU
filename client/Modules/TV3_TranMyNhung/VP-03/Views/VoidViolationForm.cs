#nullable disable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ThuVienDAU.Circulation.VP03
{
    public partial class VoidViolationForm : StyledForm
    {
        private readonly VoidViolationService _service;

        private readonly TextBox _txtKeyword = new TextBox { Width = 220, PlaceholderText = "Mã thẻ / họ tên / số ĐKCB / nhan đề / mã VP" };
        private readonly ComboBox _cboStatusFilter = new ComboBox { Width = 170, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly CheckBox _chkShowVoided = new CheckBox { Text = "Hiển thị cả phiếu đã hủy", Checked = true, Visible = false, AutoSize = true, Padding = new Padding(6, 5, 0, 0) };
        private readonly Button _btnSearch = new Button { Text = "Tìm kiếm", Width = 120 };

        private readonly DataGridView _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };

        private readonly TextBox _txtReason = new TextBox { Width = 380 };
        private readonly Button _btnVoid = new Button { Text = "Xác nhận hủy hiệu lực phiếu phạt", Width = 230, Height = 36, Enabled = false };

        private readonly ThuVienDAU.Presentation.UiGridPager _pager;
        private List<ViolationLookupItem> _items = new List<ViolationLookupItem>();

        public VoidViolationForm(ThuVienDAU.Models.SessionInfo session)
        {
            _service = new VoidViolationService(session);
            _pager = ThuVienDAU.Presentation.UiGridPager.Attach(_grid, 330);
            Text = "VP-03 · Danh sách và hủy hiệu lực phiếu vi phạm (Quản lý thư viện)";
            Size = new Size(1040, 580);
            StartPosition = FormStartPosition.CenterParent;

            _cboStatusFilter.Items.AddRange(new object[] { "Tất cả trạng thái", "Chưa xử lý", "Đã xử lý", "Đã hủy hiệu lực" });
            _cboStatusFilter.SelectedIndex = 0;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, Padding = new Padding(12) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var grpTop = new GroupBox { Text = "1. Tra cứu danh sách vi phạm (kể cả đã xử lý)", Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(10) };
            var topRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            topRow.Controls.Add(new Label { Text = "Mã thẻ / Họ tên / ĐKCB / Mã VP:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            topRow.Controls.Add(_txtKeyword);
            topRow.Controls.Add(new Label { Text = "Trạng thái:", AutoSize = true, Padding = new Padding(8, 6, 0, 0) });
            topRow.Controls.Add(_cboStatusFilter);
            topRow.Controls.Add(_chkShowVoided);
            topRow.Controls.Add(_btnSearch);
            grpTop.Controls.Add(topRow);

            _grid.Columns.Add("Id", "Mã VP");
            _grid.Columns.Add("Reader", "Độc giả");
            _grid.Columns.Add("Book", "Tài liệu liên quan");
            _grid.Columns.Add("Type", "Loại vi phạm");
            _grid.Columns.Add("Amount", "Số tiền");
            _grid.Columns.Add("Status", "Trạng thái");
            _grid.Columns.Add("Receipt", "Chứng từ thu");
            _grid.Columns.Add("CreatedAt", "Ngày lập");
            _grid.Columns.Add("Desc", "Mô tả & Lịch sử xử lý");

            var grpBottom = new GroupBox { Text = "2. Hủy hiệu lực (Yêu cầu quyền QUAN_LY_THU_VIEN & Bắt buộc ghi lý do)", Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(10) };
            var bottomRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };


            bottomRow.Controls.Add(new Label { Text = "Lý do hủy hiệu lực:", AutoSize = true, Padding = new Padding(8, 6, 0, 0) });
            bottomRow.Controls.Add(_txtReason);
            bottomRow.Controls.Add(_btnVoid);
            grpBottom.Controls.Add(bottomRow);

            root.Controls.Add(grpTop, 0, 0);
            root.Controls.Add(_grid, 0, 1);
            root.Controls.Add(grpBottom, 0, 2);
            Controls.Add(root);

            _btnSearch.Click += async (s, e) => await LoadDataAsync();
            _txtKeyword.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await LoadDataAsync(); } };
            _cboStatusFilter.SelectedIndexChanged += (s, e) => RenderGrid(resetPage: true);
            _chkShowVoided.CheckedChanged += async (s, e) => await LoadDataAsync();
            _grid.SelectionChanged += (s, e) => UpdateVoidButton();
            _btnVoid.Click += async (s, e) => await SubmitVoidAsync();

            Load += async (s, e) => await LoadDataAsync();
            ConfigureRefresh(() => LoadDataAsync(keepPage: true));
        }

        private string SelectedStatusCode => _cboStatusFilter.SelectedIndex switch
        {
            1 => "CHUA_XU_LY",
            2 => "DA_XU_LY",
            3 => "DA_HUY",
            _ => ""
        };

        private async Task LoadDataAsync(bool keepPage = false)
        {
            try
            {
                _btnSearch.Enabled = false;
                _items = await _service.SearchViolationsAsync(_txtKeyword.Text, includeVoided: true);
                if (IsDisposed) return;
                RenderGrid(resetPage: !keepPage);
            }
            catch (Exception ex)
            {
                if (!IsDisposed) UiDialog.Show(this, ex.Message, "Lỗi tải danh sách vi phạm", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed) _btnSearch.Enabled = true;
            }
        }

        private void RenderGrid(bool resetPage)
        {
            var statusCode = SelectedStatusCode;
            var filtered = string.IsNullOrEmpty(statusCode)
                ? _items
                : _items.Where(x => string.Equals(x.Status, statusCode, StringComparison.Ordinal)).ToList();

            _pager.SetManual(filtered.Count, (offset, count) =>
            {
                _grid.Rows.Clear();
                for (int i = 0; i < count; i++)
                {
                    var x = filtered[offset + i];
                    var bookText = string.IsNullOrWhiteSpace(x.RegistrationNumber)
                        ? x.TitleName
                        : $"[{x.RegistrationNumber}] {x.TitleName}";
                    int idx = _grid.Rows.Add(
                        $"#{x.ViolationId}",
                        $"{x.ReaderName} ({x.ReaderCode})",
                        bookText,
                        ThuVienDAU.Circulation.ViolationDisplay.TypeLabel(x.ViolationType),
                        $"{x.Amount:N0} đ",
                        ThuVienDAU.Circulation.ViolationDisplay.StatusLabel(x.Status, x.ReceiptId, x.Amount),
                        x.ReceiptId.HasValue ? $"Phiếu thu #{x.ReceiptId.Value}" : x.Amount <= 0 ? "Không thu tiền" : "Chưa thu tiền",
                        x.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                        x.Description);
                    _grid.Rows[idx].Tag = x;

                    if (x.Status == "DA_HUY")
                        _grid.Rows[idx].DefaultCellStyle.ForeColor = Color.Gray;
                    else if (x.Status == "DA_XU_LY")
                        _grid.Rows[idx].DefaultCellStyle.ForeColor = Color.DarkGreen;
                    else
                        _grid.Rows[idx].DefaultCellStyle.ForeColor = Color.Firebrick;
                }
                UpdateVoidButton();
            }, resetPage: resetPage);
        }

        private void UpdateVoidButton()
        {
            if (_grid.CurrentRow?.Tag is ViolationLookupItem item)
                _btnVoid.Enabled = item.Status != "DA_HUY";
            else
                _btnVoid.Enabled = false;
        }

        private async Task SubmitVoidAsync()
        {
            if (_grid.CurrentRow?.Tag is not ViolationLookupItem selected) return;

            string warn = selected.ReceiptId.HasValue
                ? $"Phiếu phạt #{selected.ViolationId} ĐÃ THU TIỀN (Chứng từ PhieuThu #{selected.ReceiptId.Value}).\nKhi hủy hiệu lực, hệ thống vẫn GIỮ NGUYÊN chứng từ tiền đã thu và ghi nhật ký đối soát.\n\nBạn có chắc chắn muốn tiếp tục?"
                : $"Bạn có chắc chắn muốn hủy hiệu lực phiếu phạt #{selected.ViolationId} ({selected.Amount:N0} đ) của độc giả {selected.ReaderName}?";

            if (UiDialog.Show(this, warn, "Xác nhận hủy hiệu lực", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                _btnVoid.Enabled = false;
                var req = new VoidViolationRequest
                {
                    ViolationId = selected.ViolationId,

                    Reason = _txtReason.Text
                };

                var res = await _service.VoidViolationAsync(req);
                if (IsDisposed) return;

                string receiptNote = res.HasExistingReceipt
                    ? $"\nChứng từ thu tiền: Vẫn giữ nguyên PhieuThu #{res.ReceiptId.Value} theo quy định kế toán."
                    : "";
                string unlockNote = "\nQuyền mượn giữ nguyên; Thủ thư quyết định mở riêng sau khi kiểm tra điều kiện.";

                UiDialog.Show(this,
                    $"Đã hủy hiệu lực phiếu phạt #{res.ViolationId} thành công!\n" +
                    $"Người duyệt hủy: {res.ManagerName} | Thời gian: {res.VoidedAt:dd/MM/yyyy HH:mm}\n" +
                    $"Lý do đã lưu nhật ký: {res.Reason}" + receiptNote + unlockNote,
                    "Hoàn tất hủy phiếu phạt", MessageBoxButtons.OK, MessageBoxIcon.Information);

                if (IsDisposed) return;
                _txtReason.Clear();
                await LoadDataAsync();
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                {
                    UiDialog.Show(this, ex.Message, "Không thể hủy hiệu lực", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    UpdateVoidButton();
                }
            }
        }
    }
}
