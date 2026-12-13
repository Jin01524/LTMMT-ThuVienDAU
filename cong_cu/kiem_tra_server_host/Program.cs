using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using ThuVienDAU.Configuration;
using ThuVienDAU.Protocol;
using ThuVienDAU.Server.Hosting;

var count = 0;
var config = Path.Combine(AppContext.BaseDirectory, "appsettings.local.json");
var previous = File.Exists(config) ? File.ReadAllBytes(config) : null;
try
{
    File.WriteAllText(config, "{\"Other\":{\"preserved\":true}}");
    var options = new DatabaseOptions { Server = "127.0.0.1", Port = (uint)FreePort(), Database = "HostFixture", User = "fixture", Password = "host-fixture-secret", SslMode = "Disabled" };
    options.Save();
    using (var saved = JsonDocument.Parse(File.ReadAllText(config)))
        Check(saved.RootElement.GetProperty("Other").GetProperty("preserved").GetBoolean(), "save preserves other configuration sections");
    Check(DatabaseOptions.Load().Password == options.Password, "saved connection settings can be reloaded");
    var validConfig = File.ReadAllText(config);
    try { new DatabaseOptions { Port = 0 }.Save(); throw new Exception("Invalid config accepted"); }
    catch (InvalidOperationException) { Check(File.ReadAllText(config) == validConfig, "invalid save leaves config intact"); }

    var server = new TcpServerHost();
    var logs = new ConcurrentQueue<ServerLogEntry>();
    server.Log += _ => throw new InvalidOperationException("broken observer");
    server.Log += logs.Enqueue;
    var port = FreePort();
    using (var stop = new CancellationTokenSource())
    {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void State(bool active) { if (active) ready.TrySetResult(); }
        server.RunningChanged += State;
        var run = server.RunAsync(new("127.0.0.1", port), stop.Token);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Check(server.IsRunning && !run.IsCompleted, "listener signals ready only while running");
        Check((await Send(port, new(1, "ping", "PING"))).Success, "same production dispatcher serves PING");
        await Throws<InvalidOperationException>(() => server.RunAsync(new("127.0.0.1", port), stop.Token), "double start rejected");
        var rejected = await Send(port, new(1, "secret-id", "unknown-secret-command", JsonSerializer.SerializeToElement(new { password = "payload-secret" }), "session-secret"));
        Check(!rejected.Success, "unknown request receives a controlled rejection");
        var joinedLogs = string.Join("\n", logs.Select(x => x.Message));
        Check(logs.Any(x => x.Level == "WARN")
            && joinedLogs.Contains("Socket phục vụ:")
            && joinedLogs.Contains("Tiếp nhận kết nối từ client")
            && joinedLogs.Contains("Gói tin chuỗi")
            && joinedLogs.Contains("gửi phản hồi")
            && logs.Any(x => x.Message.Contains("Kiểm tra TCP")),
            "logs record listening socket, accepted client, packet bytes, and response telemetry");
        Check(!joinedLogs.Contains("secret", StringComparison.OrdinalIgnoreCase), "logs omit credentials, tokens, arbitrary commands and request identifiers");

        using var incomplete = new TcpClient();
        await incomplete.ConnectAsync(IPAddress.Loopback, port);
        await incomplete.GetStream().WriteAsync(new byte[] { 0, 0 });
        stop.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(3));
        Check(!server.IsRunning, "stop drains an incomplete TCP frame and resets state");
        server.RunningChanged -= State;
    }
    using (var stop = new CancellationTokenSource())
    {
        var run = server.RunAsync(new("127.0.0.1", port), stop.Token);
        Check((await Send(port, new(1, "restart", "PING"))).Success, "same host and TCP port can restart after stop");
        stop.Cancel(); await run.WaitAsync(TimeSpan.FromSeconds(3));
    }
    using (var occupied = new TcpListener(IPAddress.Loopback, 0))
    {
        occupied.Start();
        var busyPort = ((IPEndPoint)occupied.LocalEndpoint).Port;
        await Throws<SocketException>(() => server.RunAsync(new("127.0.0.1", busyPort), CancellationToken.None), "busy port fails without leaving running state");
        Check(!server.IsRunning, "failed bind leaves host stopped");
    }
    using (var stop = new CancellationTokenSource())
    {
        var run = server.RunAsync(new("127.0.0.1", port), stop.Token);
        Check((await Send(port, new(1, "retry", "PING"))).Success, "host can start again after bind failure");
        stop.Cancel(); await run.WaitAsync(TimeSpan.FromSeconds(3));
    }
    using (var stop = new CancellationTokenSource())
    {
        stop.Cancel();
        await server.RunAsync(new("127.0.0.1", port), stop.Token);
        Check(!server.IsRunning, "pre-cancelled launch never opens listener");
    }
    Check(StartupError.Describe(new JsonException("password=private")) == "File cấu hình JSON không hợp lệ. Kiểm tra appsettings.local.json.", "JSON parse errors are redacted");
    Console.WriteLine($"PASS {count} host/configuration lifecycle checks");
}
finally
{
    if (previous is null) File.Delete(config); else File.WriteAllBytes(config, previous);
}

void Check(bool condition, string name)
{
    if (!condition) throw new Exception(name);
    count++; Console.WriteLine("PASS " + name);
}
async Task Throws<T>(Func<Task> operation, string name) where T : Exception
{
    try { await operation(); }
    catch (T) { Check(true, name); return; }
    throw new Exception("Expected " + typeof(T).Name + ": " + name);
}
static int FreePort()
{
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start(); return ((IPEndPoint)listener.LocalEndpoint).Port;
}
static async Task<TcpResponse> Send(int port, TcpRequest request)
{
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
    using var client = new TcpClient();
    await client.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
    await TcpProtocol.WriteAsync(client.GetStream(), request, timeout.Token);
    return await TcpProtocol.ReadAsync<TcpResponse>(client.GetStream(), timeout.Token);
}
