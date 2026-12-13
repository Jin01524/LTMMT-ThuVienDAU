using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using ThuVienDAU.Configuration;
using ThuVienDAU.Data;
using ThuVienDAU.Server.Hosting;

namespace ThuVienDAU.ServerLauncher;

public sealed class ServerLauncherForm : Form
{
    private readonly TextBox mysqlHost = Input("mysql-host", "localhost");
    private readonly NumericUpDown mysqlPort = PortInput("mysql-port", 3306);
    private readonly TextBox database = Input("mysql-database", "ThuVienDAU");
    private readonly TextBox mysqlUser = Input("mysql-user", "root");
    private readonly TextBox mysqlPassword = Input("mysql-password", "", true);
    private readonly ComboBox ssl = new() { Name = "mysql-ssl", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly TextBox tcpHost = Input("tcp-host", "127.0.0.1");
    private readonly NumericUpDown tcpPort = PortInput("tcp-port", 5080);
    private readonly TextBox adminName = Input("initial-admin-name", "quantri");
    private readonly TextBox adminPassword = Input("initial-admin-password", "", true);
    private readonly Button start = Button("Khởi chạy", "start-server", true);
    private readonly Button stop = Button("Dừng server", "stop-server");
    private readonly Button clearLog = Button("Xóa log hiển thị", "clear-log");
    private readonly Label status = Label("Chưa khởi chạy", "server-status", bold: true);
    private readonly Label notification = Label("Điền thông tin MySQL rồi chọn Khởi chạy. CSDL chưa tồn tại sẽ được tạo tự động.", "startup-message");
    private readonly RichTextBox logView = new()
    {
        Name = "server-log", Dock = DockStyle.Fill, ReadOnly = true, WordWrap = true,
        DetectUrls = false, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White,
        Font = new Font("Consolas", 9.5f), HideSelection = false
    };
    private readonly TableLayoutPanel settings;
    private readonly Channel<ServerLogEntry> logs = Channel.CreateBounded<ServerLogEntry>(new BoundedChannelOptions(1000)
    {
        FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true, SingleWriter = false
    });
    private readonly System.Windows.Forms.Timer logTimer = new() { Interval = 150 };
    private CancellationTokenSource? runCancellation;
    private Task? runTask;
    private Task? lifecycleTask;
    private volatile bool serving;
    private bool stopping;
    private bool closing;
    private bool allowClose;
    private string[] secrets = [];

    public ServerLauncherForm(bool loadConfiguration = true)
    {
        Name = "server-launcher";
        Text = "Thư viện DAU — Khởi chạy server";
        Font = LauncherTheme.Font();
        BackColor = Color.White;
        ForeColor = LauncherTheme.Ink;
        ClientSize = new Size(1100, 790);
        MinimumSize = new Size(960, 720);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        Padding = new Padding(22, 16, 22, 16);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Margin = Padding.Empty };
        foreach (var height in new[] { 74, 282, 42, 48, 42 }) root.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        root.Controls.Add(BuildHeader(), 0, 0);
        settings = BuildSettings();
        root.Controls.Add(settings, 0, 1);
        notification.Dock = DockStyle.Fill;
        notification.TextAlign = ContentAlignment.MiddleLeft;
        notification.ForeColor = LauncherTheme.Muted;
        root.Controls.Add(notification, 0, 2);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false };
        start.Width = 145; stop.Width = 145;
        actions.Controls.AddRange([start, stop]);
        root.Controls.Add(actions, 0, 3);
        var logHeader = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        logHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        var logTitle = Label("NHẬT KÝ KẾT NỐI SOCKET & GÓI TIN", bold: true);
        logTitle.Dock = DockStyle.Fill; logTitle.TextAlign = ContentAlignment.MiddleLeft;
        clearLog.Dock = DockStyle.Fill; clearLog.Margin = new Padding(0, 3, 0, 5);
        logHeader.Controls.Add(logTitle, 0, 0); logHeader.Controls.Add(clearLog, 1, 0);
        root.Controls.Add(logHeader, 0, 4);
        root.Controls.Add(logView, 0, 5);
        var footer = Label("Log hiển thị trong cửa sổ này; không ghi mật khẩu, token hoặc nội dung hồ sơ độc giả.");
        footer.Dock = DockStyle.Fill; footer.ForeColor = LauncherTheme.Muted; footer.Font = LauncherTheme.Font(9);
        footer.TextAlign = ContentAlignment.BottomLeft;
        root.Controls.Add(footer, 0, 6);
        Controls.Add(root);
        AcceptButton = start;
        stop.Enabled = false;
        ssl.Items.AddRange(["Preferred", "Required", "Disabled", "VerifyCA", "VerifyFull"]);
        ssl.SelectedItem = "Preferred";

        start.Click += async (_, _) =>
        {
            if (lifecycleTask is { IsCompleted: false }) return;
            lifecycleTask = StartServerAsync();
            await lifecycleTask;
        };
        stop.Click += (_, _) => StopServer();
        clearLog.Click += (_, _) => { while (logs.Reader.TryRead(out _)) { } logView.Clear(); };
        logTimer.Tick += (_, _) => DrainLogs();
        logTimer.Start();
        FormClosing += ClosingAsync;
        if (loadConfiguration) LoadConfiguration();
    }

    private Control BuildHeader()
    {
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
        header.Controls.Add(new PictureBox { Image = LauncherTheme.LoadLogo(), SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 14, 12) }, 0, 0);
        var titles = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, Margin = Padding.Empty };
        titles.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        var title = Label("SERVER THƯ VIỆN DAU", bold: true); title.Font = LauncherTheme.Font(18, FontStyle.Bold); title.ForeColor = LauncherTheme.Primary; title.Dock = DockStyle.Fill;
        var subtitle = Label("Đại học Kiến trúc Đà Nẵng · Kết nối TCP"); subtitle.ForeColor = LauncherTheme.Muted; subtitle.Dock = DockStyle.Fill;
        titles.Controls.Add(title, 0, 0); titles.Controls.Add(subtitle, 0, 1);
        header.Controls.Add(titles, 1, 0);
        status.Dock = DockStyle.Fill; status.TextAlign = ContentAlignment.MiddleRight;
        status.ForeColor = LauncherTheme.Muted;
        header.Controls.Add(status, 2, 0);
        return header;
    }

    private TableLayoutPanel BuildSettings()
    {
        var columns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        var mysql = Section("KẾT NỐI MYSQL", new Padding(0, 0, 18, 0));
        mysql.Controls.Add(Pair(Field("Máy chủ MySQL", mysqlHost), Field("Cổng MySQL", mysqlPort), 72), 0, 1);
        mysql.Controls.Add(Field("Tên cơ sở dữ liệu", database), 0, 2);
        mysql.Controls.Add(Pair(Field("Tài khoản MySQL", mysqlUser), Field("Mật khẩu MySQL", mysqlPassword)), 0, 3);
        mysql.Controls.Add(Pair(Field("Kết nối SSL", ssl), Hint("Bật MySQL; tài khoản cần\nquyền tạo CSDL lần đầu.")), 0, 4);
        var server = Section("SERVER VÀ QUẢN TRỊ BAN ĐẦU", new Padding(18, 0, 0, 0));
        server.Controls.Add(Pair(Field("Địa chỉ lắng nghe TCP", tcpHost), Field("Cổng TCP", tcpPort), 72), 0, 1);
        server.Controls.Add(Pair(Field("Tên quản trị ban đầu", adminName), Field("Mật khẩu quản trị ban đầu", adminPassword)), 0, 2);
        server.Controls.Add(Hint("Chỉ tạo quản trị khi CSDL chưa có tài khoản.\nMật khẩu tối thiểu 8 ký tự."), 0, 3);
        server.Controls.Add(Hint("Khởi chạy sẽ lưu kết nối trên máy này.\nMật khẩu quản trị không lưu trong file."), 0, 4);
        columns.Controls.Add(mysql, 0, 0); columns.Controls.Add(server, 1, 0);
        return columns;
    }

    private static TableLayoutPanel Section(string title, Padding margin)
    {
        var section = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1, Margin = margin };
        section.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        for (var i = 0; i < 4; i++) section.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
        var heading = Label(title, bold: true); heading.Dock = DockStyle.Fill; heading.Font = LauncherTheme.Font(11, FontStyle.Bold);
        section.Controls.Add(heading, 0, 0);
        return section;
    }

    private static Control Pair(Control first, Control second, float firstPercent = 50)
    {
        var pair = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        pair.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, firstPercent));
        pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100 - firstPercent));
        first.Margin = new Padding(0, 0, 10, 0); second.Margin = new Padding(0, 0, 0, 0);
        pair.Controls.Add(first, 0, 0); pair.Controls.Add(second, 1, 0);
        return pair;
    }

    private static Control Field(string title, Control input)
    {
        var field = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 0, 0, 5) };
        field.RowStyles.Add(new RowStyle(SizeType.Absolute, 23)); field.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var label = Label(title); label.Dock = DockStyle.Fill;
        input.AccessibleName = title;
        input.Dock = DockStyle.Fill; input.Margin = Padding.Empty;
        field.Controls.Add(label, 0, 0); field.Controls.Add(input, 0, 1);
        return field;
    }

    private static Control Hint(string value)
    {
        var label = Label(value); label.Dock = DockStyle.Fill; label.ForeColor = LauncherTheme.Muted; label.Font = LauncherTheme.Font(9);
        label.TextAlign = ContentAlignment.MiddleLeft;
        return label;
    }

    private static TextBox Input(string name, string value, bool password = false) => new()
    {
        Name = name, Text = value, UseSystemPasswordChar = password, MaxLength = password ? 256 : 200,
        BorderStyle = BorderStyle.FixedSingle, Font = LauncherTheme.Font()
    };

    private static NumericUpDown PortInput(string name, int value) => new()
    {
        Name = name, Minimum = 1, Maximum = 65535, Value = value, BorderStyle = BorderStyle.FixedSingle, Font = LauncherTheme.Font()
    };

    private static Label Label(string value, string name = "", bool bold = false) => new()
    {
        Name = name, Text = value, AutoSize = false, Margin = Padding.Empty, UseMnemonic = false,
        Font = LauncherTheme.Font(10, bold ? FontStyle.Bold : FontStyle.Regular)
    };

    private static Button Button(string title, string name, bool primary = false)
    {
        var button = new Button
        {
            Text = title, Name = name, Height = 36, Width = 160, FlatStyle = FlatStyle.Flat,
            BackColor = primary ? LauncherTheme.Primary : Color.White,
            ForeColor = primary ? Color.White : LauncherTheme.Primary,
            Font = LauncherTheme.Font(10, FontStyle.Bold), Margin = new Padding(0, 4, 12, 4), UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderColor = LauncherTheme.Primary;
        button.FlatAppearance.BorderSize = primary ? 0 : 1;
        return button;
    }

    private void LoadConfiguration()
    {
        if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "appsettings.local.json"))) return;
        try
        {
            var options = DatabaseOptions.Load();
            mysqlHost.Text = options.Server; mysqlPort.Value = options.Port; database.Text = options.Database;
            mysqlUser.Text = options.User; mysqlPassword.Text = options.Password;
            ssl.SelectedItem = ssl.Items.Cast<string>().FirstOrDefault(s => s.Equals(options.SslMode, StringComparison.OrdinalIgnoreCase)) ?? "Preferred";
            Enqueue("THÔNG TIN", "Đã nạp cấu hình kết nối được lưu trên máy.");
        }
        catch (Exception exception) when (exception is IOException or JsonException or InvalidOperationException or UnauthorizedAccessException)
        {
            notification.Text = "Cấu hình đã lưu chưa hợp lệ. Kiểm tra các ô nhập rồi Khởi chạy để lưu lại.";
            notification.ForeColor = LauncherTheme.Primary;
            Enqueue("CẢNH BÁO", "Không nạp được cấu hình đã lưu; kiểm tra lại thông tin kết nối.");
        }
    }

    private async Task StartServerAsync()
    {
        if (runTask is { IsCompleted: false } || closing) return;
        if (!IPAddress.TryParse(tcpHost.Text.Trim(), out _) || string.IsNullOrWhiteSpace(mysqlHost.Text) ||
            string.IsNullOrWhiteSpace(database.Text) || string.IsNullOrWhiteSpace(mysqlUser.Text))
        {
            SetMessage("Kiểm tra địa chỉ IP lắng nghe TCP, máy chủ MySQL, tên CSDL và tài khoản MySQL.", true);
            return;
        }
        var options = new DatabaseOptions
        {
            Server = mysqlHost.Text.Trim(), Port = (uint)mysqlPort.Value, Database = database.Text.Trim(), User = mysqlUser.Text.Trim(),
            Password = mysqlPassword.Text, SslMode = ssl.SelectedItem as string ?? "Preferred"
        };
        var hostOptions = new ServerHostOptions(tcpHost.Text.Trim(), (int)tcpPort.Value);
        var initialName = adminName.Text.Trim();
        var initialPassword = adminPassword.Text;
        Volatile.Write(ref secrets, new[] { options.Password, initialPassword }.Where(s => s.Length > 0).ToArray());
        stopping = false; serving = false;
        runCancellation = new CancellationTokenSource();
        var cancellation = runCancellation;
        SetBusy(true);
        SetMessage("Đang kết nối MySQL, kiểm tra và chuẩn bị CSDL…", false);
        status.Text = "Đang khởi chạy…"; status.ForeColor = LauncherTheme.Primary;
        runTask = Task.Run(async () =>
        {
            options.Save();
            Enqueue("THÔNG TIN", "Đã lưu cấu hình kết nối trên máy.");
            var bootstrap = new DatabaseBootstrapper();
            await bootstrap.EnsureCreatedAsync(options, message => Enqueue("CSDL", message), cancellation.Token).ConfigureAwait(false);
            await bootstrap.EnsureInitialAdministratorAsync(options, initialName, initialPassword, cancellation.Token).ConfigureAwait(false);
            Enqueue("THÔNG TIN", "CSDL đã sẵn sàng. Đang mở cổng TCP…");
            var host = new TcpServerHost();
            host.Log += entry => logs.Writer.TryWrite(entry with { Message = Redact(entry.Message) });
            host.RunningChanged += running => serving = running;
            await host.RunAsync(hostOptions, cancellation.Token).ConfigureAwait(false);
        }, cancellation.Token);
        try
        {
            await runTask;
            SetMessage("Server đã dừng. Có thể điều chỉnh cấu hình và khởi chạy lại.", false);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            Enqueue("THÔNG TIN", "Đã dừng thao tác khởi chạy/server theo yêu cầu.");
            SetMessage("Server đã dừng. Có thể khởi chạy lại.", false);
        }
        catch (Exception exception)
        {
            var message = DescribeError(exception);
            Enqueue("LỖI", message);
            SetMessage(message, true);
        }
        finally
        {
            serving = false; stopping = false;
            cancellation.Dispose();
            if (ReferenceEquals(runCancellation, cancellation)) runCancellation = null;
            SetBusy(false);
            status.Text = "Đã dừng"; status.ForeColor = LauncherTheme.Muted;
            adminPassword.Clear();
            DrainLogs();
        }
    }

    private void StopServer()
    {
        if (runCancellation is null || stopping) return;
        stopping = true;
        stop.Enabled = false;
        status.Text = "Đang dừng…"; status.ForeColor = LauncherTheme.Primary;
        Enqueue("THÔNG TIN", "Đang dừng server và chờ các kết nối kết thúc…");
        runCancellation.Cancel();
    }

    private void SetBusy(bool busy)
    {
        settings.Enabled = !busy;
        start.Enabled = !busy && !closing;
        stop.Enabled = busy && !stopping;
    }

    private void SetMessage(string value, bool error)
    {
        notification.Text = value;
        notification.ForeColor = error ? LauncherTheme.Primary : LauncherTheme.Muted;
    }

    private void Enqueue(string level, string message) => logs.Writer.TryWrite(new ServerLogEntry(DateTimeOffset.Now, level, Redact(message)));

    private string Redact(string message)
    {
        foreach (var secret in Volatile.Read(ref secrets)) message = message.Replace(secret, "••••", StringComparison.Ordinal);
        message = message.Replace('\r', ' ').Replace('\n', ' ');
        return message.Length > 1000 ? message[..1000] + "…" : message;
    }

    private string DescribeError(Exception exception)
    {
        var message = Redact(StartupError.Describe(exception));
        return message.Contains("SELECT ", StringComparison.OrdinalIgnoreCase) || message.Contains("INSERT ", StringComparison.OrdinalIgnoreCase) || message.Contains("CREATE TABLE", StringComparison.OrdinalIgnoreCase)
            ? "Khởi tạo CSDL chưa hoàn tất. Kiểm tra phiên bản MySQL, quyền truy cập và cấu trúc CSDL trước khi thử lại."
            : message;
    }

    private void DrainLogs()
    {
        var buffer = new StringBuilder();
        for (var n = 0; n < 150 && logs.Reader.TryRead(out var entry); n++)
            buffer.Append('[').Append(entry.Timestamp.ToLocalTime().ToString("HH:mm:ss")).Append("] ").Append(entry.Level).Append("  ").AppendLine(entry.Message);
        if (buffer.Length > 0)
        {
            logView.AppendText(buffer.ToString());
            if (logView.TextLength > 180_000)
            {
                var firstLine = logView.GetLineFromCharIndex(logView.TextLength - 140_000) + 1;
                var firstCharacter = logView.GetFirstCharIndexFromLine(firstLine);
                if (firstCharacter > 0) { logView.Select(0, firstCharacter); logView.SelectedText = ""; }
            }
            logView.SelectionStart = logView.TextLength; logView.ScrollToCaret();
        }
        if (serving && !stopping)
        {
            status.Text = "Đang phục vụ"; status.ForeColor = LauncherTheme.Success;
            var lanInfo = GetLanIpv4Summary();
            SetMessage($"Socket phục vụ: {tcpHost.Text}:{tcpPort.Value}" + (string.IsNullOrEmpty(lanInfo) ? "" : $" | IPv4 LAN: {lanInfo}") + " — Đang tiếp nhận kết nối và gói tin từ client.", false);
        }
    }

    private static string GetLanIpv4Summary()
    {
        try
        {
            var ips = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up
                    && n.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Where(u => u.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                .Select(u => u.Address.ToString())
                .Distinct()
                .ToArray();
            return string.Join(", ", ips);
        }
        catch { return ""; }
    }

    private async void ClosingAsync(object? sender, FormClosingEventArgs e)
    {
        if (allowClose || lifecycleTask is null || lifecycleTask.IsCompleted) return;
        e.Cancel = true;
        if (closing) return;
        closing = true;
        start.Enabled = false;
        StopServer();
        try { await lifecycleTask; }
        catch (Exception) { /* StartServerAsync owns user-visible error reporting. */ }
        finally { allowClose = true; Close(); }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            logTimer.Stop(); logTimer.Dispose();
            foreach (var picture in Controls.OfType<TableLayoutPanel>().SelectMany(p => p.Controls.OfType<TableLayoutPanel>()).SelectMany(p => p.Controls.OfType<PictureBox>())) picture.Image?.Dispose();
        }
        base.Dispose(disposing);
    }
}
