#nullable disable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ThuVienDAU.Circulation.VP02
{
    public partial class FineReceiptForm : StyledForm
    {
        private readonly FineReceiptService _service;

        private readonly TextBox _txtKeyword = new TextBox { Width = 220, PlaceholderText = "Mã độc giả / họ tên / số ĐKCB / mã VP" };
        private readonly ComboBox _cboStatusFilter = new ComboBox { Width = 160, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Button _btnSearch = new Button { Text = "Tìm kiếm", Width = 140 };

        private readonly DataGridView _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };

        private readonly ComboBox _cboMethod = new ComboBox { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _txtNote = new TextBox { Width = 260 };
        private readonly Label _lblTotal = new Label { AutoSize = true, Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold), Text = "Đã chọn: 0 khoản | Tổng thu: 0 đ" };
        private readonly Button _btnCollect = new Button { Text = "Thu tiền & Xem biên lai", Width = 190, Height = 36, Enabled = false };

        private readonly ThuVienDAU.Presentation.UiGridPager _pager;
        private readonly HashSet<int> _selectedIds = [];
        private List<UnpaidViolationItem> _items = new List<UnpaidViolationItem>();

        public FineReceiptForm(ThuVienDAU.Models.SessionInfo session)
        {
            _service = new FineReceiptService(session);
            _pager = ThuVienDAU.Presentation.UiGridPager.Attach(_grid, 340);
            Text = "VP-02 · Thu tiền và biên lai (TV03 - Trần Mỹ Nhung)";
            Size = new Size(1040, 580);
            StartPosition = FormStartPosition.CenterParent;

            _cboMethod.Items.AddRange(new object[] { "TIEN_MAT", "CHUYEN_KHOAN" });
            _cboMethod.SelectedIndex = 0;

            _cboStatusFilter.Items.AddRange(new object[] { "Tất cả trạng thái", "Chưa xử lý", "Đã xử lý", "Đã hủy hiệu lực" });
            _cboStatusFilter.SelectedIndex = 0;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, Padding = new Padding(12) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var grpTop = new GroupBox { Text = "1. Tra cứu vi phạm & thu tiền", Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(10) };
            var topRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            topRow.Controls.Add(new Label { Text = "Mã thẻ / Họ tên / ĐKCB / Mã VP:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            topRow.Controls.Add(_txtKeyword);
            topRow.Controls.Add(new Label { Text = "Trạng thái:", AutoSize = true, Padding = new Padding(8, 6, 0, 0) });
            topRow.Controls.Add(_cboStatusFilter);
            topRow.Controls.Add(_btnSearch);
            grpTop.Controls.Add(topRow);

            var chkCol = new DataGridViewCheckBoxColumn { Name = "Selected", HeaderText = "Chọn thu", Width = 70 };
            _grid.Columns.Add(chkCol);
            _grid.Columns.Add("ViolationId", "Mã VP");
            _grid.Columns.Add("Reader", "Độc giả");
            _grid.Columns.Add("Type", "Loại vi phạm");
            _grid.Columns.Add("Book", "Tài liệu liên quan");
            _grid.Columns.Add("Amount", "Số tiền");
            _grid.Columns.Add("Status", "Trạng thái");
            _grid.Columns.Add("CreatedAt", "Ngày lập");
            _grid.Columns.Add("Desc", "Căn cứ / Mô tả");

            foreach (DataGridViewColumn col in _grid.Columns)
            {
                if (col.Name != "Selected") col.ReadOnly = true;
            }

            var grpBottom = new GroupBox { Text = "2. Lập biên lai thu tiền (gộp nhiều khoản cùng độc giả)", Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(10) };
            var bottomRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            bottomRow.Controls.Add(new Label { Text = "Hình thức thu:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            bottomRow.Controls.Add(_cboMethod);
            bottomRow.Controls.Add(new Label { Text = "Ghi chú biên lai:", AutoSize = true, Padding = new Padding(8, 6, 0, 0) });
            bottomRow.Controls.Add(_txtNote);
            bottomRow.Controls.Add(_lblTotal);
            bottomRow.Controls.Add(_btnCollect);
            grpBottom.Controls.Add(bottomRow);

            root.Controls.Add(grpTop, 0, 0);
            root.Controls.Add(_grid, 0, 1);
            root.Controls.Add(grpBottom, 0, 2);
            Controls.Add(root);

            _btnSearch.Click += async (s, e) => await LoadDataAsync();
            _cboStatusFilter.SelectedIndexChanged += (s, e) => RenderGrid(resetPage: true);
            _txtKeyword.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await LoadDataAsync(); } };
            _grid.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (_grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            _grid.CellValueChanged += (s, e) =>
            {
                if (e.ColumnIndex == 0 && e.RowIndex >= 0 && _grid.Rows[e.RowIndex].Tag is UnpaidViolationItem item)
                {
                    bool collectable = IsCollectable(item);
                    if (Convert.ToBoolean(_grid.Rows[e.RowIndex].Cells[0].Value ?? false))
                    {
                        if (!collectable)
                        {
                            _grid.Rows[e.RowIndex].Cells[0].Value = false;
                            return;
                        }
                        _selectedIds.Add(item.ViolationId);
                    }
                    else _selectedIds.Remove(item.ViolationId);
                    RecalculateSelected();
                }
            };
            _btnCollect.Click += async (s, e) => await SubmitCollectAsync();

            Load += async (s, e) => await LoadDataAsync();
            ConfigureRefresh(() => LoadDataAsync(keepPage: true), () => _selectedIds.Count > 0 || _grid.Rows.Cast<DataGridViewRow>().Any(row => Convert.ToBoolean(row.Cells["Selected"].Value ?? false)));
        }

        private static bool IsCollectable(UnpaidViolationItem x)
            => string.Equals(x.Status ?? "CHUA_XU_LY", "CHUA_XU_LY", StringComparison.Ordinal) && x.Amount > 0;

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
                _items = await _service.GetUnpaidViolationsAsync(_txtKeyword.Text, includeProcessed: true);
                if (IsDisposed) return;
                _selectedIds.Clear();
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
                : _items.Where(x => string.Equals(x.Status ?? "CHUA_XU_LY", statusCode, StringComparison.Ordinal)).ToList();

            _pager.SetManual(filtered.Count, (offset, count) =>
            {
                _grid.Rows.Clear();
                for (int i = 0; i < count; i++)
                {
                    var x = filtered[offset + i];
                    bool collectable = IsCollectable(x);
                    var docText = string.IsNullOrWhiteSpace(x.RegistrationNumber) && string.IsNullOrWhiteSpace(x.Barcode)
                        ? x.TitleName
                        : $"[{(string.IsNullOrWhiteSpace(x.RegistrationNumber) ? x.Barcode : x.RegistrationNumber)}] {x.TitleName}";
                    int idx = _grid.Rows.Add(
                        collectable && _selectedIds.Contains(x.ViolationId),
                        $"#{x.ViolationId}",
                        $"{x.ReaderName} ({x.ReaderCode})",
                        ThuVienDAU.Circulation.ViolationDisplay.TypeLabel(x.ViolationType),
                        docText,
                        $"{x.Amount:N0} đ",
                        ThuVienDAU.Circulation.ViolationDisplay.StatusLabel(x.Status, x.ReceiptId, x.Amount),
                        x.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                        x.Description);
                    var row = _grid.Rows[idx];
                    row.Tag = x;
                    row.Cells["Selected"].ReadOnly = !collectable;
                    if (x.Status == "DA_HUY") row.DefaultCellStyle.ForeColor = Color.Gray;
                    else if (x.Status == "DA_XU_LY") row.DefaultCellStyle.ForeColor = Color.DarkGreen;
                }
            }, resetPage: resetPage);

            RecalculateSelected();
        }

        private List<UnpaidViolationItem> GetCheckedItems()
            => _items.Where(x => _selectedIds.Contains(x.ViolationId)).ToList();

        private void RecalculateSelected()
        {
            var selected = GetCheckedItems();
            decimal sum = selected.Sum(x => x.Amount);
            bool sameReader = selected.Select(x => x.ReaderId).Distinct().Count() <= 1;

            _lblTotal.ForeColor = sameReader ? Color.DarkGreen : Color.Firebrick;
            _lblTotal.Text = sameReader
                ? $"Đã chọn: {selected.Count} khoản | Tổng thu: {sum:N0} đ   "
                : "Lỗi: Chỉ được chọn các khoản của CÙNG MỘT độc giả!   ";

            _btnCollect.Enabled = selected.Count > 0 && sameReader;
        }

        private async Task SubmitCollectAsync()
        {
            var selected = GetCheckedItems();
            if (selected.Count == 0) return;

            try
            {
                _btnCollect.Enabled = false;
                var req = new CollectFineRequest
                {

                    PaymentMethod = _cboMethod.SelectedItem?.ToString() ?? "TIEN_MAT",
                    ReferenceNote = _txtNote.Text.Trim(),
                    ViolationIds = selected.Select(x => x.ViolationId).ToList()
                };

                var receipt = await _service.CollectFinesAsync(req);

                await _service.PreviewAsync(this,"RECEIPT",receipt.ReceiptId);
                string unlockNote = "\nQuyền mượn giữ nguyên; Thủ thư quyết định mở riêng sau khi kiểm tra điều kiện.";

                UiDialog.Show(this,
                    $"BIÊN LAI THU TIỀN #{receipt.ReceiptCode}\n" +
                    $"Độc giả: {receipt.ReaderName} ({receipt.ReaderCode})\n" +
                    $"Người thu: {receipt.CollectorName} | Ngày thu: {receipt.CollectedAt:dd/MM/yyyy HH:mm}\n" +
                    $"Hình thức: {receipt.PaymentMethod} | Số khoản thu: {receipt.ItemCount}\n" +
                    $"Tổng tiền đã thu: {receipt.TotalAmount:N0} đ\n" +
                    $"Căn cứ thu: {receipt.BasisSummary}" + unlockNote,
                    "Hoàn tất thu tiền phạt", MessageBoxButtons.OK, MessageBoxIcon.Information);

                _txtNote.Clear();
                _cboMethod.SelectedIndex = 0;
                await LoadDataAsync();
            }
            catch (Exception ex)
            {
                UiDialog.Show(this, ex.Message, "Không thể lập biên lai", MessageBoxButtons.OK, MessageBoxIcon.Error);
                RecalculateSelected();
            }
        }
    }
}
