using System.Runtime.InteropServices;
using ThuVienDAU.Models;

namespace ThuVienDAU.Forms;

public sealed partial class ReaderDirectoryForm
{
    private void ConfigureReaderCopy()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false };
        menu.Items.Add("Sao chép ô", null, (_, _) => CopyReaderCell());
        menu.Items.Add("Sao chép mã trường", null, (_, _) => CopyReaderValue((grid.CurrentRow?.DataBoundItem as ReaderProfile)?.SchoolId));
        menu.Items.Add("Sao chép họ tên", null, (_, _) => CopyReaderValue((grid.CurrentRow?.DataBoundItem as ReaderProfile)?.Name));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sao chép thông tin độc giả", null, (_, _) => CopyReaderRow());
        var permissionSeparator = new ToolStripSeparator();
        var permissionItem = new ToolStripMenuItem("Khóa / mở quyền mượn", null, async (_, _) => await OpenReaderEditDialogAsync());
        menu.Items.Add(permissionSeparator);
        menu.Items.Add(permissionItem);
        menu.Opening += (_, e) =>
        {
            if (grid.CurrentRow is null)
            {
                e.Cancel = true;
                return;
            }
            var isLibrarian = sessionContext.Current?.Role == "THU_THU";
            permissionSeparator.Visible = permissionItem.Visible = isLibrarian;
        };
        grid.ContextMenuStrip = menu;
        grid.Disposed += (_, _) => menu.Dispose();
        grid.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            var hit = grid.HitTest(e.X, e.Y);
            if (hit.RowIndex < 0)
            {
                grid.CurrentCell = null;
                grid.ClearSelection();
                return;
            }
            var column = hit.ColumnIndex >= 0
                ? hit.ColumnIndex
                : grid.Columns.Cast<DataGridViewColumn>().FirstOrDefault(c => c.Visible)?.Index ?? -1;
            if (column < 0) { grid.CurrentCell = null; grid.ClearSelection(); return; }
            grid.CurrentCell = grid.Rows[hit.RowIndex].Cells[column];
            grid.Rows[hit.RowIndex].Selected = true;
        };
        grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex >= 0) CopyReaderCell(); };
        grid.KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.C)
            {
                e.Handled = e.SuppressKeyPress = true;
                if (e.Shift) CopyReaderRow(); else CopyReaderCell();
            }
        };
    }

    private void CopyReaderCell() => CopyReaderValue(grid.CurrentCell?.FormattedValue?.ToString());

    private void CopyReaderRow()
    {
        if (grid.CurrentRow is not { } row) return;
        CopyReaderValue(string.Join(Environment.NewLine, grid.Columns.Cast<DataGridViewColumn>()
            .Where(c => c.Visible).OrderBy(c => c.DisplayIndex)
            .Select(c => c.HeaderText + ": " + row.Cells[c.Index].FormattedValue)));
    }

    private void CopyReaderValue(string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        try
        {
            Clipboard.SetText(value);
            if (TopLevelControl is MainForm main) main.Shell.SetStatus("Đã sao chép thông tin độc giả.");
        }
        catch (ExternalException)
        {
            UiDialog.Show(this, "Bộ nhớ sao chép đang được ứng dụng khác sử dụng. Vui lòng thử lại.", "Sao chép", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
