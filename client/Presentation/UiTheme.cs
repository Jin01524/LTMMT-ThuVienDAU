using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace ThuVienDAU.Presentation;

public static class UiTheme
{
    [DllImport("user32.dll")] private static extern uint GetDpiForSystem();
    public static float ScaleFactor { get; } = GetDpiForSystem()/96f;
    public static int Px(int value) => (int)Math.Round(value*ScaleFactor);
    public static Size Size(int width,int height) => new(Px(width),Px(height));
    public static Padding Insets(int value) => new(Px(value));
    public static Padding Insets(int left,int top,int right,int bottom) => new(Px(left),Px(top),Px(right),Px(bottom));
    public static Rectangle Rect(int x,int y,int width,int height) => new(Px(x),Px(y),Px(width),Px(height));
    public static readonly Color Primary = ColorTranslator.FromHtml("#b8240b"), PrimaryHover = ColorTranslator.FromHtml("#941c08"),
        Canvas = ColorTranslator.FromHtml("#faf9f8"), Ink = ColorTranslator.FromHtml("#302622"), Text = ColorTranslator.FromHtml("#352f2c"),
        Muted = ColorTranslator.FromHtml("#68605c"), Line = ColorTranslator.FromHtml("#e5dfdb"), Tint = ColorTranslator.FromHtml("#fff0eb"),
        InputLine = ColorTranslator.FromHtml("#95857d"), Success = ColorTranslator.FromHtml("#21603f"), Warning = ColorTranslator.FromHtml("#805000");
    private static readonly PrivateFontCollection Fonts = new();
    private static readonly List<IntPtr> FontMemory = [];
    private static readonly Dictionary<(float, FontStyle), Font> FontCache = [];
    private static readonly HashSet<Control> Themed = [];
    private static readonly HashSet<DataGridView> AutoSizedGrids = [];
    public static Image Logo { get; } = LoadLogo();
    public static Image RefreshIcon { get; } = LoadRefreshIcon();
    public static Image FirstIcon { get; } = CreatePagerIcon(PagerIconKind.First);
    public static Image PrevIcon { get; } = CreatePagerIcon(PagerIconKind.Prev);
    public static Image NextIcon { get; } = CreatePagerIcon(PagerIconKind.Next);
    public static Image LastIcon { get; } = CreatePagerIcon(PagerIconKind.Last);
    static UiTheme()
    {
        foreach (var name in new[] { "Roboto-Regular.ttf", "Roboto-Bold.ttf" })
        {
            using var stream = typeof(UiTheme).Assembly.GetManifestResourceStream("ThuVienDAU.Assets." + name)
                ?? throw new InvalidOperationException("Thiếu font Roboto được đóng gói trong ứng dụng.");
            using var bytes = new MemoryStream(); stream.CopyTo(bytes); var data = bytes.ToArray();
            var memory = Marshal.AllocCoTaskMem(data.Length); Marshal.Copy(data, 0, memory, data.Length);
            Fonts.AddMemoryFont(memory, data.Length); uint count = 0; AddFontMemResourceEx(memory, (uint)data.Length, IntPtr.Zero, ref count);
            FontMemory.Add(memory); // Process-private GDI fonts must outlive every native control.
        }
    }
    [DllImport("gdi32.dll")] private static extern IntPtr AddFontMemResourceEx(IntPtr memory, uint length, IntPtr reserved, ref uint count);
    public static Font Font(float pixels = 15, FontStyle style = FontStyle.Regular)
    {
        if (!FontCache.TryGetValue((pixels, style), out var font))
            FontCache[(pixels, style)] = font = new Font(Fonts.Families.First(f => f.Name == "Roboto"), pixels*ScaleFactor, style, GraphicsUnit.Pixel);
        return font;
    }
    private static Image LoadLogo()
    {
        using var stream = typeof(UiTheme).Assembly.GetManifestResourceStream("ThuVienDAU.Assets.logo-dau.png")
            ?? throw new InvalidOperationException("Thiếu logo trong ứng dụng.");
        using var image = Image.FromStream(stream); return new Bitmap(image);
    }
    private static Image LoadRefreshIcon()
    {
        using var stream = typeof(UiTheme).Assembly.GetManifestResourceStream("ThuVienDAU.Assets.refresh.png")
            ?? throw new InvalidOperationException("Thiếu biểu tượng làm mới trong ứng dụng.");
        using var image = Image.FromStream(stream);
        return new Bitmap(image, Size(20, 20));
    }
    private enum PagerIconKind { First, Prev, Next, Last }
    private static Image CreatePagerIcon(PagerIconKind kind)
    {
        var size = Size(16, 16);
        var bitmap = new Bitmap(size.Width, size.Height);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float s = size.Width / 16f;
        using var brush = new SolidBrush(Ink);
        PointF[] Triangle(float x1, float x2, float x3) => [new(x1 * s, 3f * s), new(x2 * s, 8f * s), new(x3 * s, 13f * s)];
        switch (kind)
        {
            case PagerIconKind.First:
                g.FillRectangle(brush, 2.5f * s, 3f * s, 2f * s, 10f * s);
                g.FillPolygon(brush, Triangle(12.5f, 5.5f, 12.5f));
                break;
            case PagerIconKind.Prev:
                g.FillPolygon(brush, Triangle(11.5f, 4.5f, 11.5f));
                break;
            case PagerIconKind.Next:
                g.FillPolygon(brush, Triangle(4.5f, 11.5f, 4.5f));
                break;
            case PagerIconKind.Last:
                g.FillPolygon(brush, Triangle(3.5f, 10.5f, 3.5f));
                g.FillRectangle(brush, 11.5f * s, 3f * s, 2f * s, 10f * s);
                break;
        }
        return bitmap;
    }
    public static IEnumerable<Control> Descendants(Control control)
    {
        foreach (Control child in control.Controls) { yield return child; foreach (var nested in Descendants(child)) yield return nested; }
    }
    public static void Apply(Control root)
    {
        if (root is not UiShell && root is not UiStack && root is not UiCard && root is not UiField && root is not UiColumns)
        {
            var old = root.Font;
            if (old.FontFamily.Name != "Roboto") root.Font = Font(Math.Max(14, old.SizeInPoints * 96 / 72), old.Bold ? FontStyle.Bold : FontStyle.Regular);
        }
        if (root is DataGridView grid) StyleGrid(grid);
        else if (root is Button button) StyleButton(button);
        else if (root is ComboBox combo)
        {
            combo.Font=Font(15); combo.FlatStyle = FlatStyle.Flat; combo.BackColor = Color.White; combo.ForeColor = Text;
            if (Themed.Add(combo))
            {
                combo.FormattingEnabled = true;
                combo.Format += (_, e) => { if (e.ListItem is string code) e.Value = UiText.Display(code); };
                combo.MouseWheel += (_, e) => { if (!combo.DroppedDown) BlockWheelAndScrollParent(combo, e); };
                combo.Disposed += (_, _) => Themed.Remove(combo);
            }
        }
        else if (root is NumericUpDown numeric)
        {
            numeric.Font = Font(15); numeric.BackColor = Color.White; numeric.ForeColor = Text;
            if (Themed.Add(numeric))
            {
                numeric.MouseWheel += (_, e) => BlockWheelAndScrollParent(numeric, e);
                numeric.Disposed += (_, _) => Themed.Remove(numeric);
            }
        }
        else if (root is TextBox text) { text.Font=Font(15); text.ForeColor = Text; text.BackColor = text.ReadOnly ? Color.FromArgb(245, 242, 240) : Color.White; }
        else if (root is DateTimePicker date) { date.Font=Font(15); if (date.CustomFormat != "HH:mm") { date.Format = DateTimePickerFormat.Custom; date.CustomFormat = "dd/MM/yyyy"; } }
        else if (root is TabControl tabs) { tabs.Font = Font(14); tabs.Padding = new Point(17, 9); }
        else if (root is TabPage page) { page.BackColor = Color.White; page.Padding = new Padding(12); }
        else if (root is Label label && (label.ForeColor == SystemColors.ControlText || label.ForeColor == Color.DarkBlue)) label.ForeColor = Text;
        foreach (Control child in root.Controls) Apply(child);
    }
    private static void BlockWheelAndScrollParent(Control control, MouseEventArgs e)
    {
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
        for (Control? parent = control.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is ScrollableControl { AutoScroll: true, VerticalScroll.Visible: true } scroller)
            {
                int next = Math.Clamp(-scroller.AutoScrollPosition.Y - e.Delta / 2, 0, scroller.VerticalScroll.Maximum);
                scroller.AutoScrollPosition = new Point(-scroller.AutoScrollPosition.X, next);
                break;
            }
        }
    }
    public static void PrimaryButton(Button button) { button.Tag = "ui-primary"; StyleButton(button); }
    public static void DangerButton(Button button) { button.Tag = "ui-danger"; StyleButton(button); }
    public static void StyleButton(Button button)
    {
        if (button is UiNavButton || Equals(button.Tag,"ui-nav-header")) return;
        button.Font = Font(14, FontStyle.Bold); button.FlatStyle = FlatStyle.Flat; button.UseVisualStyleBackColor = false;
        var iconSide = Equals(button.Tag, "ui-refresh") ? 40 : Equals(button.Tag, "ui-icon") ? 38 : 0;
        button.MinimumSize = iconSide > 0 ? Size(iconSide, iconSide) : new Size(Math.Min(button.Width, Px(80)), Px(40)); button.Height = Math.Max(Px(iconSide > 0 ? iconSide : 40), button.Height);
        button.Padding = new Padding(Px(12), Px(6), Px(12), Px(6)); button.FlatAppearance.BorderSize = 0;
        button.BackColor = Equals(button.Tag, "ui-primary") ? Primary : Color.White;
        button.ForeColor = Equals(button.Tag, "ui-primary") ? Color.White : Equals(button.Tag, "ui-danger") ? Primary : Text;
        if (!Themed.Add(button)) return;
        button.Paint += (_, e) =>
        {
            var rect = new Rectangle(0, 0, button.Width - 1, button.Height - 1); var primary = Equals(button.Tag, "ui-primary");
            var danger = Equals(button.Tag, "ui-danger");var link=Equals(button.Tag,"ui-link"); var hover = button.ClientRectangle.Contains(button.PointToClient(Cursor.Position));
            var background = !button.Enabled ? Color.FromArgb(242, 239, 237) : primary ? hover ? PrimaryHover : Primary : danger ? Color.FromArgb(255, 240, 238) : hover ? Color.FromArgb(255, 244, 239) : Color.White;
            Control? backgroundParent=button.Parent;
            while(backgroundParent is not null && backgroundParent.BackColor.A==0)backgroundParent=backgroundParent.Parent;
            e.Graphics.Clear(backgroundParent?.BackColor??Canvas);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using var shape = Round(rect, 6);
            using var fill = new SolidBrush(background); e.Graphics.FillPath(fill, shape);
            using var border = new Pen(!button.Enabled ? Line : primary || danger ? Primary : InputLine); if(!link)e.Graphics.DrawPath(border, shape);
            if(button.Image is { } icon)
            {
                var point=new Point((button.Width-icon.Width)/2,(button.Height-icon.Height)/2);
                if(button.Enabled)e.Graphics.DrawImage(icon,point);else ControlPaint.DrawImageDisabled(e.Graphics,icon,point.X,point.Y,background);
            }
            else TextRenderer.DrawText(e.Graphics, button.UseMnemonic ? button.Text.Replace("&&", "\0").Replace("&", "").Replace("\0", "&") : button.Text, button.Font, Rectangle.Inflate(rect, -8, -3), !button.Enabled ? Muted : primary ? Color.White : danger ? Primary : Text, (link?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter) | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (button.Focused && button.ShowFocusCuesForUi()) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(rect, -4, -4));
        };
        button.EnabledChanged += (_, _) => button.Invalidate(); button.MouseEnter += (_, _) => button.Invalidate(); button.MouseLeave += (_, _) => button.Invalidate();
        button.Disposed += (_, _) => Themed.Remove(button);
    }
    private static bool ShowFocusCuesForUi(this Button button) => button.Focused;
    public static void StyleGrid(DataGridView grid)
    {
        grid.BackgroundColor = Color.White; grid.BorderStyle = BorderStyle.None; grid.EnableHeadersVisualStyles = false;
        grid.RowHeadersVisible = false; grid.GridColor = Line; grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single; grid.ColumnHeadersHeight = Px(38);
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.AllowUserToResizeColumns = true;
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(246, 243, 241), ForeColor = Muted, Font = Font(12, FontStyle.Bold), Padding = new Padding(10, 0, 8, 0), SelectionBackColor = Color.FromArgb(246, 243, 241), SelectionForeColor = Muted };
        grid.DefaultCellStyle = new DataGridViewCellStyle { Font = Font(14), ForeColor = Text, BackColor = Color.White, SelectionBackColor = Tint, SelectionForeColor = Text, Padding = new Padding(10, 5, 8, 5), NullValue = "—", WrapMode = DataGridViewTriState.False };
        grid.RowTemplate.Height = Px(44); grid.AlternatingRowsDefaultCellStyle.BackColor = Color.White; grid.AllowUserToResizeRows = false;
        if (!Themed.Add(grid)) return;
        grid.DataBindingComplete += (_, _) =>
        {
            foreach (DataGridViewColumn column in grid.Columns)
            {
                if (UiText.Columns.TryGetValue(column.DataPropertyName, out var name) || UiText.Columns.TryGetValue(column.Name, out name)) column.HeaderText = name;
                if (column.DataPropertyName is "Revision" or "PhienBan" or "PhienBanHoSo") column.Visible = false;
                if (column.Visible && column.MinimumWidth < 70) column.MinimumWidth = column is DataGridViewCheckBoxColumn ? 42 : 70;
                column.Resizable = DataGridViewTriState.True;
            }
            if (grid.ReadOnly && grid.Columns.Count > 0 && !AutoSizedGrids.Contains(grid))
            {
                var fitMode = grid.Rows.Count > 0
                    ? DataGridViewAutoSizeColumnsMode.DisplayedCells
                    : DataGridViewAutoSizeColumnsMode.ColumnHeader;
                foreach (DataGridViewColumn column in grid.Columns)
                {
                    if (!column.Visible) continue;
                    var preferred = column.GetPreferredWidth(fitMode == DataGridViewAutoSizeColumnsMode.DisplayedCells
                        ? DataGridViewAutoSizeColumnMode.DisplayedCells
                        : DataGridViewAutoSizeColumnMode.ColumnHeader, true);
                    column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                    column.Width = Math.Max(column.MinimumWidth, preferred + Px(8));
                }
                grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
                if (grid.Rows.Count > 0) AutoSizedGrids.Add(grid);
            }
        };
        grid.CellFormatting += (_, e) => { if (e.Value is string value && UiText.Codes.TryGetValue(value, out var label)) { e.Value = label; e.FormattingApplied = true; } };
        grid.Disposed += (_, _) => { Themed.Remove(grid); AutoSizedGrids.Remove(grid); };
        UiGridSelection.Attach(grid);
    }
    public static GraphicsPath Round(Rectangle rectangle, int radius)
    {
        var path = new GraphicsPath(); var diameter = radius * 2;
        if (rectangle.Width < diameter || rectangle.Height < diameter) { path.AddRectangle(rectangle); return path; }
        path.AddArc(rectangle.Left, rectangle.Top, diameter, diameter, 180, 90); path.AddArc(rectangle.Right - diameter, rectangle.Top, diameter, diameter, 270, 90);
        path.AddArc(rectangle.Right - diameter, rectangle.Bottom - diameter, diameter, diameter, 0, 90); path.AddArc(rectangle.Left, rectangle.Bottom - diameter, diameter, diameter, 90, 90); path.CloseFigure(); return path;
    }
}

public class StyledForm : Form
{
    private bool configured;
    private Func<Task>? workspaceRefresh;
    private Func<bool>? refreshDiscardsChanges;
    public bool CanRefreshWorkspace => workspaceRefresh is not null;
    public bool RefreshDiscardsChanges => refreshDiscardsChanges?.Invoke() ?? false;
    protected void ConfigureRefresh(Func<Task> refresh, Func<bool>? discardsChanges = null)
    {
        workspaceRefresh = refresh;
        refreshDiscardsChanges = discardsChanges;
    }
    public Task RefreshWorkspaceAsync() => workspaceRefresh?.Invoke() ?? Task.CompletedTask;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string WorkspaceRoute { get; set; } = "";
    public StyledForm() { Font = UiTheme.Font(); BackColor = UiTheme.Canvas; AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true; }
    protected virtual void ConfigureWorkspace() { }
    protected override void OnLoad(EventArgs e)
    {
        if (!configured) { configured = true; ConfigureWorkspace(); UiTheme.Apply(this); }
        base.OnLoad(e);
    }
}
