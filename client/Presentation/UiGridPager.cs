using System.Data;
using System.Runtime.CompilerServices;
using ThuVienDAU.Catalog;

namespace ThuVienDAU.Presentation;

public sealed class UiGridPager : Panel
{
    public const int DefaultPageSize = 5;
    private static readonly ConditionalWeakTable<DataGridView, UiGridPager> Registry = new();

    private readonly DataGridView grid;
    private readonly Button firstButton;
    private readonly Button prevButton;
    private readonly Button nextButton;
    private readonly Button lastButton;
    private readonly Label infoLabel;
    private readonly ToolTip toolTip = new();

    private Action<int, int>? sliceRenderer;
    private int minGridHeight = 260;

    public int PageSize { get; } = DefaultPageSize;
    public int CurrentPage { get; private set; } = 1;
    public int TotalItems { get; private set; }
    public int TotalPages => Math.Max(1, (TotalItems + PageSize - 1) / PageSize);

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int MinGridHeight
    {
        get => minGridHeight;
        set
        {
            minGridHeight = Math.Max(120, value);
            FitGridHeight();
        }
    }

    private UiGridPager(DataGridView grid)
    {
        this.grid = grid;
        BackColor = Color.Transparent;
        Height = UiTheme.Px(44);
        Margin = Padding.Empty;

        firstButton = CreateIconButton("PagerFirstButton", "Trang đầu", UiTheme.FirstIcon, () => GoToPage(1));
        prevButton = CreateIconButton("PagerPrevButton", "Trang trước", UiTheme.PrevIcon, () => GoToPage(CurrentPage - 1));
        nextButton = CreateIconButton("PagerNextButton", "Trang sau", UiTheme.NextIcon, () => GoToPage(CurrentPage + 1));
        lastButton = CreateIconButton("PagerLastButton", "Trang cuối", UiTheme.LastIcon, () => GoToPage(TotalPages));
        infoLabel = Ui.Label("Trang 1 / 1 · 0 dòng", 13, false, 38);
        infoLabel.Name = "PagerInfoLabel";
        infoLabel.ForeColor = UiTheme.Muted;
        infoLabel.TextAlign = ContentAlignment.MiddleCenter;

        Controls.AddRange([firstButton, prevButton, infoLabel, nextButton, lastButton]);

        grid.ScrollBars = ScrollBars.Horizontal;
        grid.MouseWheel += HandleGridMouseWheel;
        grid.DataBindingComplete += (_, _) => FitGridHeight();
        grid.RowsAdded += (_, _) => FitGridHeight();
        grid.RowsRemoved += (_, _) => FitGridHeight();
        grid.ColumnWidthChanged += (_, _) => FitGridHeight();
        grid.SizeChanged += (_, _) => FitGridHeight();
        UpdateButtons();
    }

    public static UiGridPager Attach(DataGridView grid, int minHeight = 260)
    {
        if (Registry.TryGetValue(grid, out var existing))
        {
            existing.MinGridHeight = minHeight;
            return existing;
        }
        var pager = new UiGridPager(grid) { minGridHeight = Math.Max(120, minHeight) };
        Registry.Add(grid, pager);
        return pager;
    }

    public static UiGridPager? For(DataGridView grid) => Registry.TryGetValue(grid, out var pager) ? pager : null;

    public void SetItems<T>(IReadOnlyList<T> items, bool resetPage = true)
    {
        var snapshot = items as T[] ?? items.ToArray();
        SetManual(snapshot.Length, (offset, count) =>
        {
            grid.DataSource = snapshot.Skip(offset).Take(count).ToList();
        }, resetPage);
    }

    public void SetTable(TableResult result, bool resetPage = true)
    {
        SetManual(result.Dong.Length, (offset, count) =>
        {
            var table = new DataTable();
            foreach (var col in result.Cot) table.Columns.Add(col);
            for (int i = 0; i < count; i++)
                table.Rows.Add(result.Dong[offset + i].Select(x => (object?)x ?? DBNull.Value).ToArray());
            grid.DataSource = table;
        }, resetPage);
    }

    public void SetManual(int totalCount, Action<int, int> renderSlice, bool resetPage = true)
    {
        TotalItems = Math.Max(0, totalCount);
        sliceRenderer = renderSlice;
        if (resetPage) CurrentPage = 1;
        else if (CurrentPage > TotalPages) CurrentPage = TotalPages;
        RenderCurrentPage();
    }

    public void GoToPage(int page)
    {
        int clamped = Math.Clamp(page, 1, TotalPages);
        if (clamped == CurrentPage && sliceRenderer is not null) return;
        CurrentPage = clamped;
        RenderCurrentPage();
    }

    private void RenderCurrentPage()
    {
        int offset = (CurrentPage - 1) * PageSize;
        int count = Math.Clamp(TotalItems - offset, 0, PageSize);
        sliceRenderer?.Invoke(offset, count);
        if (grid.RowCount > 0 && grid.FirstDisplayedScrollingRowIndex > 0)
            grid.FirstDisplayedScrollingRowIndex = 0;
        UpdateButtons();
        FitGridHeight();
    }

    private void UpdateButtons()
    {
        bool canBack = TotalItems > 0 && CurrentPage > 1;
        bool canNext = TotalItems > 0 && CurrentPage < TotalPages;
        firstButton.Enabled = canBack;
        prevButton.Enabled = canBack;
        nextButton.Enabled = canNext;
        lastButton.Enabled = canNext;
        infoLabel.Text = $"Trang {CurrentPage} / {TotalPages} · {TotalItems} dòng";
    }

    public void FitGridHeight()
    {
        if (grid.IsDisposed || grid.Parent is not Panel host || host.BorderStyle == BorderStyle.None) return;
        int header = grid.ColumnHeadersVisible ? grid.ColumnHeadersHeight : 0;
        int rows = 0;
        foreach (DataGridViewRow row in grid.Rows) rows += row.Height;
        int visibleWidth = 0;
        foreach (DataGridViewColumn col in grid.Columns) if (col.Visible) visibleWidth += col.Width;
        int hScroll = visibleWidth > Math.Max(1, grid.ClientSize.Width) ? SystemInformation.HorizontalScrollBarHeight + 2 : 2;
        int target = Math.Max(UiTheme.Px(minGridHeight), header + rows + hScroll + 4);
        if (host.Height != target) host.Height = target;
    }

    private Button CreateIconButton(string name, string caption, Image icon, Action onClick)
    {
        var button = new Button
        {
            Name = name,
            Tag = "ui-icon",
            Image = icon,
            AccessibleName = caption,
            Size = UiTheme.Size(38, 38),
            Cursor = Cursors.Hand
        };
        UiTheme.StyleButton(button);
        toolTip.SetToolTip(button, caption);
        button.Click += (_, _) => onClick();
        return button;
    }

    private void HandleGridMouseWheel(object? sender, MouseEventArgs e)
    {
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
        for (Control? parent = grid.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is ScrollableControl { AutoScroll: true, VerticalScroll.Visible: true } scroller)
            {
                int next = Math.Clamp(-scroller.AutoScrollPosition.Y - e.Delta / 2, 0, scroller.VerticalScroll.Maximum);
                scroller.AutoScrollPosition = new Point(-scroller.AutoScrollPosition.X, next);
                break;
            }
        }
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (firstButton is null) return;
        int btn = UiTheme.Px(38);
        int gap = UiTheme.Px(8);
        int labelGap = UiTheme.Px(12);
        int infoWidth = Math.Clamp(Width - btn * 4 - gap * 2 - labelGap * 2, UiTheme.Px(120), UiTheme.Px(220));
        int totalWidth = btn * 4 + gap * 2 + labelGap * 2 + infoWidth;
        int x = Math.Max(0, (Width - totalWidth) / 2);
        int y = Math.Max(0, (Height - btn) / 2);

        firstButton.SetBounds(x, y, btn, btn);
        x += btn + gap;
        prevButton.SetBounds(x, y, btn, btn);
        x += btn + labelGap;
        infoLabel.SetBounds(x, y, infoWidth, btn);
        x += infoWidth + labelGap;
        nextButton.SetBounds(x, y, btn, btn);
        x += btn + gap;
        lastButton.SetBounds(x, y, btn, btn);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) toolTip.Dispose();
        base.Dispose(disposing);
    }
}
