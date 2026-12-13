#nullable disable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ThuVienDAU.Presentation;

namespace ThuVienDAU.Circulation.LT01
{
    public partial class BorrowForm : StyledForm
    {
        private readonly BorrowService _service;

        private readonly TextBox _txtReaderCode = new TextBox { Width = 240 };
        private readonly Button _btnFindReader = new Button { Text = "Tìm kiếm", Width = 110 };
        private readonly Label _lblReaderInfo = new Label { AutoSize = true, Text = "Chưa chọn độc giả." };

        private readonly TextBox _txtBarcode = new TextBox { Width = 240, Enabled = false };
        private readonly Button _btnAddCopy = new Button { Text = "Thêm sách", Width = 110, Enabled = false };
        private readonly Button _btnRemoveCopy = new Button { Text = "Xóa dòng chọn", Width = 120, Enabled = false };
        private readonly ComboBox _cboPurpose = new ComboBox { Width = 240, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox _cboSemesterMonths = new ComboBox { Width = 160, DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false };
        private readonly TextBox _txtPurposeNote = new TextBox { Width = 280, MaxLength = 300, PlaceholderText = "Ghi chú môn học / đề tài nghiên cứu (tùy chọn)", Enabled = false };

        private readonly DataGridView _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };

        private readonly Button _btnSubmit = new Button { Text = "Xác nhận lập phiếu mượn", Width = 190, Height = 36, Enabled = false };
        private readonly Button _btnReset = new Button { Text = "Làm mới", Width = 100, Height = 36 };

        private BorrowReaderLookup _currentReader;
        private bool _readerEligible;
        private readonly List<BorrowCopyLookup> _cart = new List<BorrowCopyLookup>();

        public BorrowForm(ThuVienDAU.Models.SessionInfo session)
        {
            _service = new BorrowService(session);
            ConfigureRefresh(() => { ResetForm(); return Task.CompletedTask; },
                () => _currentReader is not null || _cart.Count > 0 || _txtReaderCode.Text.Length > 0 || _txtBarcode.Text.Length > 0 || _cboPurpose.SelectedIndex > 0 || _txtPurposeNote.Text.Length > 0);
            _cboPurpose.Items.AddRange(new object[] { "Mượn thông thường", "Học tập / nghiên cứu (1 học kỳ)" });
            _cboPurpose.SelectedIndex = 0;
            _cboPurpose.Enabled = false;
            _cboSemesterMonths.Items.AddRange(new object[] { "4 tháng (1 học kỳ)", "5 tháng (1 học kỳ)" });
            _cboSemesterMonths.SelectedIndex = 0;
            _cboSemesterMonths.Enabled = false;
            Text = "LT-01 · Mượn sách tại quầy (TV03 - Trần Mỹ Nhung)";
            Size = new Size(880, 560);
            StartPosition = FormStartPosition.CenterParent;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, Padding = new Padding(12) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var grpReader = new GroupBox { Text = "1. Định danh độc giả bằng thẻ trường", Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(10) };
            var readerLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, AutoSize = true };
            var readerSearchRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            readerSearchRow.Controls.Add(new Label { Text = "Mã thẻ:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            readerSearchRow.Controls.Add(_txtReaderCode);
            readerSearchRow.Controls.Add(_btnFindReader);
            readerLayout.Controls.Add(readerSearchRow, 0, 0);
            readerLayout.Controls.Add(_lblReaderInfo, 0, 1);
            grpReader.Controls.Add(readerLayout);

            var grpCopy = new GroupBox { Text = "2. Tìm bản sách theo mã ĐKCB và mục đích mượn", Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(10) };
            var copyLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, AutoSize = true };
            var copyRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            copyRow.Controls.Add(new Label { Text = "Mã ĐKCB:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            copyRow.Controls.Add(_txtBarcode);
            copyRow.Controls.Add(_btnAddCopy);
            copyRow.Controls.Add(_btnRemoveCopy);
            var purposeRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            purposeRow.Controls.Add(new Label { Text = "Mục đích:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            purposeRow.Controls.Add(_cboPurpose);
            purposeRow.Controls.Add(new Label { Text = "Thời hạn:", AutoSize = true, Padding = new Padding(8, 6, 0, 0) });
            purposeRow.Controls.Add(_cboSemesterMonths);
            purposeRow.Controls.Add(_txtPurposeNote);
            copyLayout.Controls.Add(copyRow, 0, 0);
            copyLayout.Controls.Add(purposeRow, 0, 1);
            grpCopy.Controls.Add(copyLayout);

            _grid.Columns.Add("RegNo", "Số ĐKCB");
            _grid.Columns.Add("TitleName", "Nhan đề tài liệu");
            _grid.Columns.Add("Condition", "Tình trạng");
            _grid.Columns.Add("Location", "Vị trí kệ");

            var bottomBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(0, 8, 0, 0) };
            bottomBar.Controls.Add(_btnSubmit);
            bottomBar.Controls.Add(_btnReset);

            root.Controls.Add(grpReader, 0, 0);
            root.Controls.Add(grpCopy, 0, 1);
            root.Controls.Add(_grid, 0, 2);
            root.Controls.Add(bottomBar, 0, 3);
            Controls.Add(root);

            _btnFindReader.Click += async (s, e) => await FindReaderAsync();
            _txtReaderCode.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await FindReaderAsync(); } };
            _btnAddCopy.Click += async (s, e) => await AddCopyAsync();
            _txtBarcode.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await AddCopyAsync(); } };
            _btnRemoveCopy.Click += (s, e) =>
            {
                if (_grid.CurrentRow != null && _grid.CurrentRow.Index >= 0 && _grid.CurrentRow.Index < _cart.Count)
                {
                    _cart.RemoveAt(_grid.CurrentRow.Index);
                    RefreshGrid();
                }
            };
            _btnReset.Click += (s, e) => ResetForm();
            _btnSubmit.Click += async (s, e) => await SubmitBorrowAsync();
            _cboPurpose.SelectedIndexChanged += (s, e) => UpdatePurposeUi();
        }

        private bool IsStudyBorrow => _cboPurpose.SelectedIndex == 1;
        private string SelectedPurposeCode => IsStudyBorrow ? "HOC_TAP_NGHIEN_CUU" : "THONG_THUONG";
        private int? SelectedSemesterMonths => IsStudyBorrow ? (_cboSemesterMonths.SelectedIndex == 1 ? 5 : 4) : null;

        private void UpdatePurposeUi()
        {
            ApplyEligibilityState();
        }

        private void ApplyEligibilityState()
        {
            bool study = _readerEligible && IsStudyBorrow;
            _txtBarcode.Enabled = _readerEligible;
            _btnAddCopy.Enabled = _readerEligible;
            _cboPurpose.Enabled = _readerEligible;
            _cboSemesterMonths.Enabled = study;
            _txtPurposeNote.Enabled = study;
            if (!IsStudyBorrow) _txtPurposeNote.Clear();
            _grid.Enabled = _readerEligible;
            _btnRemoveCopy.Enabled = _readerEligible && _cart.Count > 0;
            _btnSubmit.Enabled = _readerEligible && _cart.Count > 0;
            UiStateChanged?.Invoke();
        }

        private async Task FindReaderAsync()
        {
            try
            {
                _btnFindReader.Enabled = false;
                var reader = await _service.LookupReaderAsync(_txtReaderCode.Text);
                _currentReader = reader;
                _cart.Clear();
                RefreshGrid();

                bool eligible = reader.CanBorrow && reader.ProfileStatus == "HOAT_DONG" && reader.UnpaidFineTotal <= 0 && reader.OverdueCount == 0 && (reader.ActiveBorrowCount + reader.ActiveReservationCount < reader.MaxBorrowLimit);
                _readerEligible = eligible;
                if (!eligible)
                {
                    _cboPurpose.SelectedIndex = 0;
                    _cboSemesterMonths.SelectedIndex = 0;
                    _txtPurposeNote.Clear();
                }
                _lblReaderInfo.ForeColor = eligible ? Color.DarkGreen : Color.Firebrick;
                _lblReaderInfo.Text = $"Họ tên: {reader.FullName} ({reader.ReaderCode}) | Nhóm: {reader.ReaderType} | Hạn: {reader.LoanDays} ngày | Đang mượn: {reader.ActiveBorrowCount} · Đặt trước: {reader.ActiveReservationCount}/{reader.MaxBorrowLimit} | Nợ phạt: {reader.UnpaidFineTotal:N0} đ";

                ApplyEligibilityState();
                if (IsDisposed) return;
                if (eligible) _txtBarcode.Focus();
                else UiDialog.Show(this, "Độc giả chưa đủ điều kiện mượn sách mới (hoặc đã đạt hạn mức gồm đang mượn và đặt trước).", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                if (!IsDisposed) UiDialog.Show(this, ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed) _btnFindReader.Enabled = true;
            }
        }

        private async Task AddCopyAsync()
        {
            if (_currentReader == null || !_readerEligible) return;
            try
            {
                _btnAddCopy.Enabled = false;
                var copy = await _service.LookupCopyAsync(_txtBarcode.Text);
                if (string.Equals(copy.TitleType, "DO_AN", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"Tài liệu đồ án '{copy.TitleName}' chỉ đọc tại phòng đọc, không cho phép mượn mang về.");
                if (copy.HeldForReaderId is int heldId)
                {
                    if (heldId != _currentReader.ReaderId)
                        throw new InvalidOperationException($"Bản sách {(string.IsNullOrWhiteSpace(copy.RegistrationNumber) ? copy.Barcode : copy.RegistrationNumber)} đang được giữ cho độc giả đã đặt trước ({copy.HeldForReaderCode} - {copy.HeldForReaderName}).");
                    throw new InvalidOperationException($"Bản sách này đang giữ cho phiếu đặt trước của {_currentReader.FullName}; vui lòng sang trang Đặt trước để nhập mã phiếu và xác nhận cho mượn.");
                }

                if (copy.Status != "SAN_SANG")
                {
                    if (copy.AvailableCopyCount == 0 && (copy.ActiveLoanCopyCount > 0 || copy.Status == "DANG_MUON"))
                    {
                        if (UiDialog.Show(this,
                            $"Đầu sách '{copy.TitleName}' hiện đã hết bản sẵn sàng ({copy.ActiveLoanCopyCount} bản đang mượn).\nBạn có muốn chuyển sang trang Đặt trước để lập phiếu đặt trước cho độc giả {_currentReader.FullName} không?",
                            "Sách đã hết bản · Chuyển sang Đặt trước", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                        {
                            ReserveForm.StagePrefill(
                                _currentReader.ReaderCode,
                                copy.TitleId.ToString(),
                                SelectedPurposeCode,
                                SelectedSemesterMonths,
                                IsStudyBorrow ? _txtPurposeNote.Text : "");
                            NativeLayouts.Navigate(this, "reserve");
                        }
                        return;
                    }
                    throw new InvalidOperationException($"Sách không sẵn sàng (Trạng thái: {copy.Status}).");
                }
                if (_cart.Any(x => x.CopyId == copy.CopyId)) throw new InvalidOperationException("Bản sách này đã có trong danh sách.");
                if (_currentReader.ActiveTitleIds.Contains(copy.TitleId) || _currentReader.ReservedTitleIds.Contains(copy.TitleId) || _cart.Any(x => x.TitleId == copy.TitleId))
                    throw new InvalidOperationException($"Chặn trùng nhan đề (đang mượn hoặc đã đặt trước): '{copy.TitleName}'.");
                if (_currentReader.ActiveBorrowCount + _currentReader.ActiveReservationCount + _cart.Count + 1 > _currentReader.MaxBorrowLimit)
                    throw new InvalidOperationException($"Vượt hạn mức tối đa {_currentReader.MaxBorrowLimit} đầu sách (đặt trước cũng tính 1 lần mượn).");

                if (IsDisposed) return;
                _cart.Add(copy);
                _txtBarcode.Clear();
                _txtBarcode.Focus();
                RefreshGrid();
            }
            catch (Exception ex)
            {
                if (!IsDisposed) UiDialog.Show(this, ex.Message, "Không thể thêm sách", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed) _btnAddCopy.Enabled = true;
            }
        }

        private async Task SubmitBorrowAsync()
        {
            if (_currentReader == null || !_readerEligible || _cart.Count == 0) return;
            try
            {
                _btnSubmit.Enabled = false;
                var receipt = await _service.CreateBorrowAsync(
                    _currentReader.ReaderId,
                    _cart.Select(x => x.CopyId).ToList(),
                    SelectedPurposeCode,
                    SelectedSemesterMonths,
                    _txtPurposeNote.Text);
                if (IsDisposed) return;
                await _service.PreviewAsync(this, "LOAN", receipt.LoanId);
                if (IsDisposed) return;
                var purposeText = string.IsNullOrWhiteSpace(receipt.BorrowPurposeLabel) ? "Mượn thông thường" : receipt.BorrowPurposeLabel;
                UiDialog.Show(this, $"Lập phiếu mượn #{receipt.LoanId} thành công!\nMục đích: {purposeText}\nHạn trả: {receipt.Items.First().DueDate:dd/MM/yyyy HH:mm}", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                if (!IsDisposed) ResetForm();
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                {
                    UiDialog.Show(this, ex.Message, "Thất bại", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    _btnSubmit.Enabled = true;
                }
            }
        }

        private void RefreshGrid()
        {
            _grid.Rows.Clear();
            foreach (var item in _cart)
                _grid.Rows.Add(string.IsNullOrWhiteSpace(item.RegistrationNumber) ? item.Barcode : item.RegistrationNumber, item.TitleName, item.Condition, item.LocationText);

            _btnRemoveCopy.Enabled = _readerEligible && _cart.Count > 0;
            _btnSubmit.Enabled = _readerEligible && _cart.Count > 0;
            UiStateChanged?.Invoke();
        }

        private void ResetForm()
        {
            _currentReader = null;
            _readerEligible = false;
            _cart.Clear();
            _txtReaderCode.Clear();
            _txtBarcode.Clear();
            _lblReaderInfo.ForeColor = SystemColors.ControlText;
            _lblReaderInfo.Text = "Chưa chọn độc giả.";
            _cboPurpose.SelectedIndex = 0;
            _cboSemesterMonths.SelectedIndex = 0;
            _txtPurposeNote.Clear();
            RefreshGrid();
            ApplyEligibilityState();
        }
    }
}
