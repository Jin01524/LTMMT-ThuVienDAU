using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using ThuVienDAU.Protocol;
using ThuVienDAU.ServerLauncher;

internal static partial class Program
{
    private static async Task TestSuccessfulStartup(ServerLauncherForm form, int mysqlPort)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
        var tcpPort = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
        Find<TextBox>(form, "mysql-host").Text = "127.0.0.1";
        Find<NumericUpDown>(form, "mysql-port").Value = mysqlPort;
        Find<TextBox>(form, "mysql-database").Text = "LauncherUiFixture";
        Find<TextBox>(form, "mysql-user").Text = "root";
        Find<TextBox>(form, "mysql-password").Clear();
        Find<ComboBox>(form, "mysql-ssl").SelectedItem = "Disabled";
        Find<NumericUpDown>(form, "tcp-port").Value = tcpPort;
        Find<TextBox>(form, "initial-admin-name").Text = "launcher-admin";
        Find<TextBox>(form, "initial-admin-password").Text = "LauncherFixture!2026";
        var start = Find<Button>(form, "start-server");
        var stop = Find<Button>(form, "stop-server");
        var status = Find<Label>(form, "server-status");
        var log = Find<RichTextBox>(form, "server-log");
        start.PerformClick();
        await WaitAsync(() => status.Text == "Đang phục vụ" || start.Enabled);
        Check(status.Text == "Đang phục vụ", "UI creates new database and starts production TCP listener");
        Check((await Send(tcpPort, "PING")).Success, "new GUI listener serves real TCP requests");
        var login = await Send(tcpPort, "AUTH_LOGIN", new { username = "launcher-admin", password = "LauncherFixture!2026" });
        Check(login.Success && login.Data?.GetProperty("role").GetString() == "QUAN_TRI", "initial GUI administrator logs in over TCP");
        var health = await Send(tcpPort, "DATABASE_HEALTH");
        Check(health.Success && string.Equals(health.Data?.GetProperty("databaseName").GetString(), "LauncherUiFixture", StringComparison.OrdinalIgnoreCase), "GUI dispatcher uses configured database");
        await Task.Delay(300);
        Check(log.Text.Contains("TCP listening") && log.Text.Contains("Socket phục vụ:") && log.Text.Contains("Tiếp nhận kết nối từ client") && log.Text.Contains("Gói tin chuỗi") && log.Text.Contains("gửi phản hồi") && log.Text.Contains("Xác thực"), "live GUI log contains socket, connection, packet, and response telemetry");
        Check(!log.Text.Contains("LauncherFixture!2026"), "GUI log does not expose initial administrator password");
        var folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../.tooling/server-launcher-ui"));
        Directory.CreateDirectory(folder);
        using(var bitmap = new Bitmap(form.Width, form.Height))
        { form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size)); bitmap.Save(Path.Combine(folder, "launcher-running.png")); }
        stop.PerformClick(); await WaitAsync(() => start.Enabled);
        Find<TextBox>(form, "initial-admin-name").Text = "ignored-user";
        Find<TextBox>(form, "initial-admin-password").Text = "IgnoredPassword!2026";
        start.PerformClick(); await WaitAsync(() => status.Text == "Đang phục vụ" || start.Enabled);
        Check(status.Text == "Đang phục vụ", "GUI restarts existing compatible database");
        Check((await Send(tcpPort, "AUTH_LOGIN", new { username = "launcher-admin", password = "LauncherFixture!2026" })).Success, "restart keeps original administrator password");
        Check(!(await Send(tcpPort, "AUTH_LOGIN", new { username = "ignored-user", password = "IgnoredPassword!2026" })).Success, "restart does not add a new administrator");
        stop.PerformClick(); await WaitAsync(() => start.Enabled);

        using var closingForm = new ServerLauncherForm(loadConfiguration: false)
        { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), ShowInTaskbar = false };
        closingForm.Show();
        Find<TextBox>(closingForm, "mysql-host").Text = "127.0.0.1";
        Find<NumericUpDown>(closingForm, "mysql-port").Value = mysqlPort;
        Find<TextBox>(closingForm, "mysql-database").Text = "LauncherUiFixture";
        Find<ComboBox>(closingForm, "mysql-ssl").SelectedItem = "Disabled";
        Find<NumericUpDown>(closingForm, "tcp-port").Value = tcpPort;
        Find<Button>(closingForm, "start-server").PerformClick();
        await WaitAsync(() => Find<Label>(closingForm, "server-status").Text == "Đang phục vụ");
        closingForm.Close();
        await WaitAsync(() => closingForm.IsDisposed);
        var released = new TcpListener(IPAddress.Loopback, tcpPort);
        try { released.Start(); Check(true, "closing running GUI waits for shutdown and releases TCP port"); }
        finally { released.Stop(); }
    }

    private static async Task<TcpResponse> Send(int port, string command, object? payload = null)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var tcp = new TcpClient(); await tcp.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
        await TcpProtocol.WriteAsync(tcp.GetStream(), new TcpRequest(1, Guid.NewGuid().ToString("N"), command,
            payload is null ? null : JsonSerializer.SerializeToElement(payload)), timeout.Token);
        return await TcpProtocol.ReadAsync<TcpResponse>(tcp.GetStream(), timeout.Token);
    }
}
