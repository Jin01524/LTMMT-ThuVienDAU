using ThuVienDAU.Models;
using ThuVienDAU.Services;

namespace ThuVienDAU.Forms;

public sealed partial class ReaderDirectoryForm : StyledForm
{
    private readonly ReaderDirectoryService readerService;
    private readonly SessionContext sessionContext;
    private readonly TextBox searchBox = new();
    private readonly DataGridView grid = new();
    private readonly UiGridPager pager;
    private ReaderFormOptions? cachedFormOptions;

    public ReaderDirectoryForm(ReaderDirectoryService readerService, SessionContext sessionContext)
    {
        this.readerService = readerService;
        this.sessionContext = sessionContext;
        pager = UiGridPager.Attach(grid);
        InitializeUi();
        ConfigureReaderCopy();
        Load += async (_, _) => await SearchAsync();
        ConfigureRefresh(async () => { cachedFormOptions = null; if (searchBox.Text.Trim().Length != 1) await SearchAsync(keepPage: true); });
    }

    private void InitializeUi()
    {
        Text = "Tra cứu độc giả và quyền mượn";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(920, 540);
        ClientSize = new Size(1100, 650);

        var searchPanel = new Panel { Dock = DockStyle.Top, Height = 58, Padding = new Padding(12) };
        searchBox.SetBounds(12, 14, 470, 30);
        searchBox.PlaceholderText = "Mã thẻ trường hoặc họ tên (để trống để xem tất cả)";
        var searchButton = new Button { Text = "Tìm kiếm", Left = 494, Top = 12, Width = 100, Height = 34 };
        searchButton.Click += async (_, _) => await SearchAsync();
        searchBox.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SearchAsync();
            }
        };
        searchPanel.Controls.AddRange([searchBox, searchButton]);

        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells;

        Controls.Add(grid);
        Controls.Add(searchPanel);
    }

    private async Task SearchAsync(bool keepPage = false)
    {
        var session = sessionContext.Current;
        if (session is null) return;

        try
        {
            var readers = await readerService.SearchAsync(session.SessionId, searchBox.Text);
            pager.SetItems(readers, resetPage: !keepPage);
            if (readers.Count == 0 && !string.IsNullOrWhiteSpace(searchBox.Text))
            {
                UiDialog.Show(this, "Không tìm thấy độc giả phù hợp.", "Tra cứu độc giả",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception exception)
        {
            UiDialog.Show(this, exception.Message, "Tra cứu độc giả",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task OpenReaderEditDialogAsync()
    {
        var session = sessionContext.Current;
        if (session is null || session.Role != "THU_THU") return;
        if (grid.CurrentRow?.DataBoundItem is not ReaderProfile reader)
        {
            UiDialog.Show(this, "Chọn hồ sơ độc giả trước.", "Cập nhật độc giả",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            UseWaitCursor = true;
            cachedFormOptions ??= await readerService.GetFormOptionsAsync(session.SessionId);
            UseWaitCursor = false;
            using var dialog = new ReaderEditDialog(reader, cachedFormOptions, readerService, session.SessionId);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                await SearchAsync(keepPage: true);
                if (!IsDisposed)
                    UiDialog.Show(this, $"Đã cập nhật thông tin và trạng thái quyền mượn của độc giả {dialog.UpdatedReader?.Name ?? reader.Name} thành công.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception exception)
        {
            UiDialog.Show(this, exception.Message, "Không mở được hộp thoại cập nhật",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (!IsDisposed) UseWaitCursor = false;
        }
    }
}
