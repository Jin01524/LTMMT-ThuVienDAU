#nullable disable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ThuVienDAU.Circulation.LT01
{
    public sealed partial class ReserveForm : StyledForm
    {
        internal sealed record ReservePrefill(string ReaderCode, string TitleKeyword, string PurposeCode, int? SemesterMonths, string PurposeNote);
        private static ReservePrefill pendingPrefill;

        internal static void StagePrefill(string readerCode, string titleKeyword, string purposeCode, int? semesterMonths, string purposeNote)
            => pendingPrefill = new(readerCode, titleKeyword, purposeCode, semesterMonths, purposeNote);

        private readonly BorrowService _service;

        private readonly TextBox _txtMatchCode = new TextBox { Name = "_txtMatchCode", Width = 220, PlaceholderText = "Ví dụ: DT-000001 hoặc 1" };
        private readonly Button _btnMatchCode = new Button { Name = "_btnMatchCode", Text = "Kiểm tra mã", Width = 120 };
        private readonly Label _lblMatchInfo = new Label { Name = "_lblMatchInfo", AutoSize = true, Text = "Nhập mã phiếu đặt trước của độc giả để so khớp và xác nhận cho mượn." };
        private readonly Button _btnConfirmLoan = new Button { Name = "_btnConfirmLoan", Text = "Xác nhận cho mượn & in phiếu mượn", Width = 240, UseMnemonic = false, Enabled = false };

        private readonly TextBox _txtReaderCode = new TextBox { Name = "_txtReaderCode", Width = 220, PlaceholderText = "Mã sinh viên / mã cán bộ" };
        private readonly Button _btnFindReader = new Button { Name = "_btnFindReader", Text = "Tìm kiếm", Width = 110 };
        private readonly Label _lblReaderInfo = new Label { Name = "_lblReaderInfo", AutoSize = true, Text = "Chưa chọn độc giả." };

        private readonly ComboBox _cboPurpose = new ComboBox { Name = "_cboPurpose", Width = 240, DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false };
        private readonly ComboBox _cboSemesterMonths = new ComboBox { Name = "_cboSemesterMonths", Width = 180, DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false };
        private readonly TextBox _txtPurposeNote = new TextBox { Name = "_txtPurposeNote", Width = 280, MaxLength = 300, PlaceholderText = "Ghi chú học tập / nghiên cứu (tùy chọn)", Enabled = false };

        private readonly TextBox _txtTitleQuery = new TextBox { Name = "_txtTitleQuery", Width = 240, PlaceholderText = "Nhan đề / mã ĐKCB / mã đầu sách", Enabled = false };
        private readonly Button _btnFindTitles = new Button { Name = "_btnFindTitles", Text = "Tìm kiếm", Width = 110, Enabled = false };
        private readonly DataGridView _gridTitles = new DataGridView
        {
            Name = "_gridTitles",
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        private readonly Button _btnCreateReserve = new Button { Name = "_btnCreateReserve", Text = "Lập phiếu đặt trước & in phiếu", Width = 220, UseMnemonic = false, Enabled = false };

        private readonly TextBox _txtListFilter = new TextBox { Name = "_txtListFilter", Width = 240, PlaceholderText = "Mã phiếu / mã thẻ / nhan đề" };
        private readonly Button _btnRefreshList = new Button { Name = "_btnRefreshList", Text = "Tìm kiếm", Width = 110 };
        private readonly DataGridView _gridReservations = new DataGridView
        {
            Name = "_gridReservations",
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        private readonly Button _btnUseForMatch = new Button { Name = "_btnUseForMatch", Text = "Đối chiếu mã phiếu", Width = 150, Enabled = false };
        private readonly Button _btnReprintSlip = new Button { Name = "_btnReprintSlip", Text = "In lại phiếu đặt trước", Width = 160, Enabled = false };
        private readonly Button _btnCancelReserve = new Button { Name = "_btnCancelReserve", Text = "Hủy đặt trước", Width = 130, Enabled = false };

        private BorrowReaderLookup _currentReader;
        private bool _readerEligible;
        private StudyReservationItem _matchedReservation;
        private List<ReservationTitleLookup> _titles = new List<ReservationTitleLookup>();
        private List<StudyReservationItem> _reservations = new List<StudyReservationItem>();

        public ReserveForm(ThuVienDAU.Models.SessionInfo session)
        {
            _service = new BorrowService(session);
            Text = "Đặt trước sách";
            Size = new Size(1020, 680);
            StartPosition = FormStartPosition.CenterParent;

            _cboPurpose.Items.AddRange(new object[] { "Mượn thông thường", "Học tập / nghiên cứu (1 học kỳ)" });
            _cboPurpose.SelectedIndex = 0;
            _cboSemesterMonths.Items.AddRange(new object[] { "4 tháng (1 học kỳ)", "5 tháng (1 học kỳ)" });
            _cboSemesterMonths.SelectedIndex = 0;

            _gridTitles.Columns.Add("TitleId", "Mã đầu sách");
            _gridTitles.Columns.Add("TitleName", "Nhan đề");
            _gridTitles.Columns.Add("Available", "Sẵn sàng");
            _gridTitles.Columns.Add("OnLoan", "Đang mượn");
            _gridTitles.Columns.Add("Pending", "Chờ đặt trước");

            _gridReservations.Columns.Add("ReservationCode", "Mã phiếu");
            _gridReservations.Columns.Add("ReaderCode", "Mã thẻ");
            _gridReservations.Columns.Add("ReaderName", "Độc giả");
            _gridReservations.Columns.Add("TitleName", "Nhan đề");
            _gridReservations.Columns.Add("Purpose", "Mục đích");
            _gridReservations.Columns.Add("Status", "Trạng thái");
            _gridReservations.Columns.Add("AssignedCopy", "Bản được giữ");

            ConfigureRefresh(() => LoadReservationsAsync(keepSelection: true),
                () => _currentReader is not null || _txtMatchCode.Text.Length > 0 || _txtTitleQuery.Text.Length > 0);

            _btnMatchCode.Click += async (s, e) => await MatchReservationCodeAsync();
            _txtMatchCode.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await MatchReservationCodeAsync(); } };
            _btnConfirmLoan.Click += async (s, e) => await ConfirmLoanAsync();

            _btnFindReader.Click += async (s, e) => await FindReaderAsync();
            _txtReaderCode.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await FindReaderAsync(); } };
            _cboPurpose.SelectedIndexChanged += (s, e) => ApplyReaderState();

            _btnFindTitles.Click += async (s, e) => await FindTitlesAsync();
            _txtTitleQuery.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await FindTitlesAsync(); } };
            _gridTitles.SelectionChanged += (s, e) => SyncButtons();
            _gridTitles.CurrentCellChanged += (s, e) => SyncButtons();
            _btnCreateReserve.Click += async (s, e) => await CreateReservationAsync();

            _btnRefreshList.Click += async (s, e) => await LoadReservationsAsync();
            _txtListFilter.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await LoadReservationsAsync(); } };
            _gridReservations.SelectionChanged += (s, e) => SyncButtons();
            _gridReservations.CurrentCellChanged += (s, e) => SyncButtons();
            _btnUseForMatch.Click += async (s, e) =>
            {
                if (SelectedReservation is not { } item) return;
                _txtMatchCode.Text = item.ReservationCode;
                RequestTab(0);
                await MatchReservationCodeAsync();
            };
            _btnReprintSlip.Click += async (s, e) =>
            {
                if (SelectedReservation is not { } item) return;
                await _service.PreviewAsync(this, "RESERVATION", (int)item.ReservationId);
            };
            _btnCancelReserve.Click += async (s, e) => await CancelSelectedAsync();

            Load += async (s, e) => await InitializeOnLoadAsync();
        }

        private bool IsStudyPurpose => _cboPurpose.SelectedIndex == 1;
        private string SelectedPurposeCode => IsStudyPurpose ? "HOC_TAP_NGHIEN_CUU" : "THONG_THUONG";
        private int? SelectedSemesterMonths => IsStudyPurpose ? (_cboSemesterMonths.SelectedIndex == 1 ? 5 : 4) : null;

        private ReservationTitleLookup SelectedTitle
        {
            get
            {
                var row = _gridTitles.CurrentRow ?? (_gridTitles.SelectedRows.Count > 0 ? _gridTitles.SelectedRows[0] : null);
                return row is { Index: >= 0 } && row.Index < _titles.Count ? _titles[row.Index] : null;
            }
        }

        private StudyReservationItem SelectedReservation
        {
            get
            {
                var row = _gridReservations.CurrentRow ?? (_gridReservations.SelectedRows.Count > 0 ? _gridReservations.SelectedRows[0] : null);
                return row is { Index: >= 0 } && row.Index < _reservations.Count ? _reservations[row.Index] : null;
            }
        }

        private async Task InitializeOnLoadAsync()
        {
            await LoadReservationsAsync();
            if (IsDisposed || pendingPrefill is not { } prefill) return;
            pendingPrefill = null;
            RequestTab(1);
            _txtReaderCode.Text = prefill.ReaderCode;
            await FindReaderAsync();
            if (IsDisposed) return;
            _cboPurpose.SelectedIndex = prefill.PurposeCode == "HOC_TAP_NGHIEN_CUU" ? 1 : 0;
            _cboSemesterMonths.SelectedIndex = prefill.SemesterMonths == 5 ? 1 : 0;
            _txtPurposeNote.Text = prefill.PurposeNote ?? "";
            _txtTitleQuery.Text = prefill.TitleKeyword;
            await FindTitlesAsync(selectFirst: true);
        }

        private void ApplyReaderState()
        {
            bool study = _readerEligible && IsStudyPurpose;
            _cboPurpose.Enabled = _readerEligible;
            _cboSemesterMonths.Enabled = study;
            _txtPurposeNote.Enabled = study;
            if (!IsStudyPurpose) _txtPurposeNote.Clear();
            _txtTitleQuery.Enabled = _readerEligible;
            _btnFindTitles.Enabled = _readerEligible;
            _gridTitles.Enabled = _readerEligible;
            SyncButtons();
            UiStateChanged?.Invoke();
        }

        private void SyncButtons()
        {
            var t = SelectedTitle;
            _btnCreateReserve.Enabled = _readerEligible && t is not null && t.AvailableCopyCount == 0 && (t.ActiveLoanCopyCount > 0 || t.PendingReservationCount > 0);
            _btnConfirmLoan.Enabled = _matchedReservation is not null && _matchedReservation.Status == "SAN_SANG_NHAN";
            var res = SelectedReservation;
            _btnUseForMatch.Enabled = res is not null;
            _btnReprintSlip.Enabled = res is not null;
            _btnCancelReserve.Enabled = res is not null && res.Status is "CHO_SACH" or "SAN_SANG_NHAN";
        }

        private async Task LoadReservationsAsync(bool keepSelection = false)
        {
            try
            {
                _btnRefreshList.Enabled = false;
                var prevId = keepSelection ? SelectedReservation?.ReservationId : null;
                _reservations = await _service.GetReservationsAsync(_txtListFilter.Text, includeCompleted: false);
                if (IsDisposed) return;
                _gridReservations.Rows.Clear();
                int restoreIdx = -1;
                for (int i = 0; i < _reservations.Count; i++)
                {
                    var r = _reservations[i];
                    var st = r.Status == "CHO_SACH" ? $"{r.StatusLabel} (#{r.QueuePosition})" : r.StatusLabel;
                    _gridReservations.Rows.Add(
                        r.ReservationCode,
                        r.ReaderCode,
                        r.ReaderName,
                        r.TitleName,
                        r.BorrowPurposeLabel,
                        st,
                        string.IsNullOrWhiteSpace(r.AssignedRegistrationNumber) ? "Chưa có" : r.AssignedRegistrationNumber);
                    if (prevId.HasValue && r.ReservationId == prevId.Value) restoreIdx = i;
                }
                if (restoreIdx >= 0 && restoreIdx < _gridReservations.Rows.Count)
                {
                    ThuVienDAU.Presentation.UiGridSelection.MarkExplicit(_gridReservations);
                    _gridReservations.CurrentCell = _gridReservations.Rows[restoreIdx].Cells[0];
                    _gridReservations.Rows[restoreIdx].Selected = true;
                }
                SyncButtons();
            }
            catch (Exception ex)
            {
                if (!IsDisposed) UiDialog.Show(this, ex.Message, "Tải danh sách đặt trước", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed) _btnRefreshList.Enabled = true;
            }
        }

        private async Task MatchReservationCodeAsync()
        {
            var code = _txtMatchCode.Text.Trim();
            if (string.IsNullOrEmpty(code))
            {
                UiDialog.Show(this, "Nhập mã phiếu đặt trước (ví dụ: DT-000001) để so khớp.", "Kiểm tra mã phiếu", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                _btnMatchCode.Enabled = false;
                var list = await _service.GetReservationsAsync(code, includeCompleted: true);
                if (IsDisposed) return;
                var normalized = code.ToUpperInvariant();
                long.TryParse(normalized.StartsWith("DT-", StringComparison.Ordinal) ? normalized[3..] : normalized, out var parsedId);
                var matched = list.FirstOrDefault(r =>
                    r.ReservationCode.Equals(code, StringComparison.OrdinalIgnoreCase)
                    || (parsedId > 0 && r.ReservationId == parsedId));
                _matchedReservation = matched;
                if (matched is null)
                {
                    _lblMatchInfo.ForeColor = Color.Firebrick;
                    _lblMatchInfo.Text = $"Không tìm thấy phiếu đặt trước có mã '{code}'.";
                }
                else if (matched.Status == "SAN_SANG_NHAN")
                {
                    _lblMatchInfo.ForeColor = Color.DarkGreen;
                    _lblMatchInfo.Text = $"Khớp phiếu {matched.ReservationCode} · Sẵn sàng giao sách!\nĐộc giả: {matched.ReaderName} ({matched.ReaderCode}) · Nhan đề: {matched.TitleName}\nBản được giữ: {matched.AssignedRegistrationNumber} · Mục đích: {matched.BorrowPurposeLabel}";
                }
                else if (matched.Status == "CHO_SACH")
                {
                    _lblMatchInfo.ForeColor = Color.DarkGoldenrod;
                    _lblMatchInfo.Text = $"Phiếu {matched.ReservationCode} · Độc giả: {matched.ReaderName} ({matched.ReaderCode})\nNhan đề: {matched.TitleName} · Trạng thái: {matched.StatusLabel} (hàng đợi #{matched.QueuePosition}) — sách chưa được trả về.";
                }
                else
                {
                    _lblMatchInfo.ForeColor = Color.Firebrick;
                    _lblMatchInfo.Text = $"Phiếu {matched.ReservationCode} · Độc giả: {matched.ReaderName} ({matched.ReaderCode})\nTrạng thái hiện tại: {matched.StatusLabel}.";
                }
                SyncButtons();
            }
            catch (Exception ex)
            {
                if (!IsDisposed) UiDialog.Show(this, ex.Message, "So khớp mã phiếu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed) _btnMatchCode.Enabled = true;
            }
        }

        private async Task ConfirmLoanAsync()
        {
            if (_matchedReservation is not { } matched || matched.Status != "SAN_SANG_NHAN") return;
            try
            {
                _btnConfirmLoan.Enabled = false;
                var receipt = await _service.ConfirmReservationLoanAsync(matched.ReservationId);
                if (IsDisposed) return;
                await _service.PreviewAsync(this, "LOAN", receipt.LoanId);
                if (IsDisposed) return;
                UiDialog.Show(this,
                    $"Đã xác nhận phiếu {matched.ReservationCode} thành Phiếu mượn #{receipt.LoanId}!\nĐộc giả: {receipt.ReaderName} ({receipt.ReaderCode})\nHạn trả bắt đầu tính từ hôm nay đến {receipt.Items.First().DueDate:dd/MM/yyyy HH:mm}.",
                    "Xác nhận cho mượn thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _matchedReservation = null;
                _txtMatchCode.Clear();
                _lblMatchInfo.ForeColor = SystemColors.ControlText;
                _lblMatchInfo.Text = "Nhập mã phiếu đặt trước của độc giả để so khớp và xác nhận cho mượn.";
                await LoadReservationsAsync();
                if (!IsDisposed && _currentReader is not null) await FindReaderAsync();
            }
            catch (Exception ex)
            {
                if (!IsDisposed) UiDialog.Show(this, ex.Message, "Không thể xác nhận cho mượn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed) SyncButtons();
            }
        }

        private async Task FindReaderAsync()
        {
            if (string.IsNullOrWhiteSpace(_txtReaderCode.Text)) return;
            try
            {
                _btnFindReader.Enabled = false;
                var reader = await _service.LookupReaderAsync(_txtReaderCode.Text);
                if (IsDisposed) return;
                _currentReader = reader;
                int usedQuota = reader.ActiveBorrowCount + reader.ActiveReservationCount;
                bool eligible = reader.CanBorrow && reader.ProfileStatus == "HOAT_DONG" && reader.UnpaidFineTotal <= 0 && reader.OverdueCount == 0 && usedQuota < reader.MaxBorrowLimit;
                _readerEligible = eligible;
                _lblReaderInfo.ForeColor = eligible ? Color.DarkGreen : Color.Firebrick;
                _lblReaderInfo.Text = $"{reader.FullName} ({reader.ReaderCode}) · {UiText.Display(reader.ReaderType)} | Hạn mức đã dùng: {usedQuota}/{reader.MaxBorrowLimit} (đang mượn: {reader.ActiveBorrowCount}, đặt trước: {reader.ActiveReservationCount}) | Nợ phạt: {reader.UnpaidFineTotal:N0} đ";
                ApplyReaderState();
                if (!eligible)
                    UiDialog.Show(this, "Độc giả chưa đủ điều kiện hoặc đã đạt hạn mức tối đa (đặt trước cũng tính 1 lần mượn).", "Không thể đặt trước", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                if (!IsDisposed) UiDialog.Show(this, ex.Message, "Tìm độc giả", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed) _btnFindReader.Enabled = true;
            }
        }

        private async Task FindTitlesAsync(bool selectFirst = false)
        {
            if (_currentReader is null || !_readerEligible) return;
            try
            {
                _btnFindTitles.Enabled = false;
                _titles = await _service.LookupReservationTitlesAsync(_txtTitleQuery.Text);
                if (IsDisposed) return;
                _gridTitles.Rows.Clear();
                foreach (var t in _titles)
                    _gridTitles.Rows.Add(t.TitleId, t.TitleName, t.AvailableCopyCount, t.ActiveLoanCopyCount, t.PendingReservationCount);
                if (selectFirst && _gridTitles.Rows.Count > 0)
                {
                    ThuVienDAU.Presentation.UiGridSelection.MarkExplicit(_gridTitles);
                    _gridTitles.CurrentCell = _gridTitles.Rows[0].Cells[0];
                    _gridTitles.Rows[0].Selected = true;
                }
                SyncButtons();
            }
            catch (Exception ex)
            {
                if (!IsDisposed) UiDialog.Show(this, ex.Message, "Tìm đầu sách", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed) _btnFindTitles.Enabled = _readerEligible;
            }
        }

        private async Task CreateReservationAsync()
        {
            if (_currentReader is null || !_readerEligible || SelectedTitle is not { } title) return;
            try
            {
                _btnCreateReserve.Enabled = false;
                var created = await _service.CreateReservationAsync(
                    _currentReader.ReaderId,
                    title.TitleId,
                    SelectedSemesterMonths,
                    IsStudyPurpose ? _txtPurposeNote.Text : "",
                    SelectedPurposeCode);
                if (IsDisposed) return;
                await _service.PreviewAsync(this, "RESERVATION", (int)created.ReservationId);
                if (IsDisposed) return;
                await FindReaderAsync();
                if (IsDisposed) return;
                await LoadReservationsAsync();
                if (IsDisposed) return;
                if (_titles.Count > 0) await FindTitlesAsync();
                if (IsDisposed) return;
                UiDialog.Show(this,
                    $"Đã lập phiếu đặt trước {created.ReservationCode} cho '{created.TitleName}' (hàng đợi #{created.QueuePosition}).\nĐộc giả mang phiếu này quay lại khi sách được trả về để xác nhận mượn.\nTrong khi đang chờ đặt trước, các bản đang mượn của đầu sách này bị chặn gia hạn tiếp.",
                    "Lập phiếu đặt trước thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                if (!IsDisposed) UiDialog.Show(this, ex.Message, "Không thể lập phiếu đặt trước", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed) SyncButtons();
            }
        }

        private async Task CancelSelectedAsync()
        {
            if (SelectedReservation is not { } res || res.Status is not ("CHO_SACH" or "SAN_SANG_NHAN")) return;
            if (UiDialog.Show(this, $"Hủy phiếu đặt trước {res.ReservationCode} của '{res.TitleName}'?", "Hủy đặt trước", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try
            {
                _btnCancelReserve.Enabled = false;
                await _service.CancelReservationAsync(res.ReservationId, "Hủy tại quầy thủ thư");
                if (IsDisposed) return;
                if (_matchedReservation?.ReservationId == res.ReservationId)
                {
                    _matchedReservation = null;
                    _lblMatchInfo.ForeColor = SystemColors.ControlText;
                    _lblMatchInfo.Text = "Nhập mã phiếu đặt trước của độc giả để so khớp và xác nhận cho mượn.";
                }
                await LoadReservationsAsync();
                if (!IsDisposed && _currentReader is not null) await FindReaderAsync();
                UiDialog.Show(this, $"Đã hủy phiếu {res.ReservationCode}.", "Đã hủy đặt trước", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                if (!IsDisposed) UiDialog.Show(this, ex.Message, "Không hủy được đặt trước", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed) SyncButtons();
            }
        }
    }
}
