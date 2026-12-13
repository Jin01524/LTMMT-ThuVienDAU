using ThuVienDAU.Configuration;
using ThuVienDAU.Data;
using ThuVienDAU.Server.Hosting;

// Console mode is retained for scripts and transport fixtures.
var host = "127.0.0.1";
var port = 5080;
int? catalogDemoAccount = null;
var initializeDatabase = false;
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--initialize-db") { initializeDatabase = true; continue; }
    if (i + 1 >= args.Length) throw new ArgumentException("Dùng --host IP --port PORT [--initialize-db].");
    switch (args[i])
    {
        case "--host": host = args[++i]; break;
        case "--port": port = int.Parse(args[++i]); break;
        case "--tv2-demo-account": catalogDemoAccount = int.Parse(args[++i]); break;
        default: throw new ArgumentException("Tham số khởi chạy không hợp lệ.");
    }
}
var options = new ServerHostOptions(host, port, catalogDemoAccount);
options.Validate();
using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; shutdown.Cancel(); };
try
{
    if (initializeDatabase)
        await new DatabaseBootstrapper().EnsureCreatedAsync(DatabaseOptions.Load(), Console.WriteLine, shutdown.Token);
    var server = new TcpServerHost();
    server.Log += entry => Console.WriteLine($"[{entry.Timestamp:HH:mm:ss}] {entry.Level} {entry.Message}");
    await server.RunAsync(options, shutdown.Token);
}
catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { }
catch (Exception e)
{
    Console.Error.WriteLine(StartupError.Describe(e));
    Environment.ExitCode = 1;
}
