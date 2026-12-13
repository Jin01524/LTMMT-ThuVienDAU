using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using ThuVienDAU.Catalog;
using ThuVienDAU.Protocol;
using ThuVienDAU.Server.Controllers;
using ThuVienDAU.Server.Services;
using ThuVienDAU.Services;

namespace ThuVienDAU.Server.Hosting;

public sealed record ServerLogEntry(DateTimeOffset Timestamp, string Level, string Message);

public sealed record ServerHostOptions(string Host = "127.0.0.1", int Port = 5080, int? CatalogDemoAccount = null)
{
    public void Validate()
    {
        if (!IPAddress.TryParse(Host, out var address) || Port is < 1 or > 65535)
            throw new ArgumentException("IP lắng nghe phải hợp lệ, cổng TCP từ 1–65535.");
        if (CatalogDemoAccount is not null && (!IPAddress.IsLoopback(address) || CatalogDemoAccount <= 0))
            throw new ArgumentException("Chế độ thử biên mục chỉ cho phép kết nối nội bộ (localhost) và mã tài khoản hợp lệ.");
    }
}

/// <summary>The same TCP listener is hosted by both the console and Windows launcher.</summary>
public sealed class TcpServerHost
{
    private int active;
    private int listening;
    public bool IsRunning => Volatile.Read(ref listening) == 1;
    public event Action<ServerLogEntry>? Log;
    public event Action<bool>? RunningChanged;

    public async Task RunAsync(ServerHostOptions options, CancellationToken cancellationToken)
    {
        options.Validate();
        if (Interlocked.CompareExchange(ref active, 1, 0) != 0)
            throw new InvalidOperationException("Server đang khởi chạy hoặc đang hoạt động.");
        using var shutdown = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var slots = new SemaphoreSlim(32);
        var listener = new TcpListener(IPAddress.Parse(options.Host), options.Port);
        var pending = new ConcurrentDictionary<long, Task>();
        var authenticationService = new AuthenticationService();
        var authentication = new AuthenticationController(authenticationService);
        var tv1 = new TV1Controller(authenticationService);
        var circulation = new ThuVienDAU.Circulation.CirculationService(authenticationService);
        var demo = options.CatalogDemoAccount is int id ? new DevelopmentCatalogSession(id) : null;
        var catalog = new CatalogController(demo is null ? authenticationService : new CombinedCatalogSession(authenticationService, demo));
        var health = new DatabaseHealthController(new DatabaseHealthService());
        var maintenance = new ServerMaintenanceGate();
        long sequence = 0;
        try
        {
            shutdown.Token.ThrowIfCancellationRequested();
            listener.Start();
            var localEndpoint = listener.LocalEndpoint.ToString() ?? $"{options.Host}:{options.Port}";
            var serverHandle = listener.Server.Handle;
            Volatile.Write(ref listening, 1);
            NotifyState(true);
            WriteLog("INFO", $"ThuVienDAU TCP listening on {options.Host}:{options.Port} | Socket phục vụ: {localEndpoint} (Handle={serverHandle}, {listener.Server.AddressFamily}/{listener.Server.ProtocolType})");
            if (IPAddress.Any.Equals(IPAddress.Parse(options.Host)))
            {
                var lanIps = GetLocalIpv4Addresses();
                if (lanIps.Length > 0)
                    WriteLog("INFO", $"Địa chỉ IPv4 LAN phục vụ kết nối từ máy client khác: {string.Join(", ", lanIps)} (cổng {((IPEndPoint)listener.LocalEndpoint).Port})");
            }
            if (demo is not null)
                Console.WriteLine("TV2 DEMO TOKEN (chỉ dùng DB thử): " + demo.Token);
            while (!shutdown.IsCancellationRequested)
            {
                await slots.WaitAsync(shutdown.Token).ConfigureAwait(false);
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(shutdown.Token).ConfigureAwait(false); }
                catch { slots.Release(); throw; }
                var connId = ++sequence;
                pending[connId] = HandleAsync(client, connId);
                _ = pending[connId].ContinueWith(_ => pending.TryRemove(connId, out var ignored), TaskScheduler.Default);
            }
        }
        catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { }
        finally
        {
            listener.Stop();
            shutdown.Cancel();
            await Task.WhenAll(pending.Values).ConfigureAwait(false);
            authenticationService.InvalidateAllSessions();
            Volatile.Write(ref listening, 0);
            Volatile.Write(ref active, 0);
            NotifyState(false);
            WriteLog("INFO", "Đã dừng server và đóng các kết nối đang xử lý.");
        }

        async Task HandleAsync(TcpClient client, long connId)
        {
            var remoteEndPoint = "không rõ";
            var serverEndPoint = $"{options.Host}:{options.Port}";
            nint socketHandle = 0;
            try
            {
                remoteEndPoint = client.Client.RemoteEndPoint?.ToString() ?? "không rõ";
                serverEndPoint = client.Client.LocalEndPoint?.ToString() ?? serverEndPoint;
                socketHandle = client.Client.Handle;
            }
            catch (ObjectDisposedException) { }
            using (client)
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                try
                {
                    WriteLog("INFO", $"[KẾT NỐI #{connId}] Tiếp nhận kết nối từ client {remoteEndPoint} -> Socket phục vụ {serverEndPoint} (SocketHandle={socketHandle}).");
                    var stream = client.GetStream();
                    var (request, requestBytes) = await TcpProtocol.ReadWithSizeAsync<TcpRequest>(stream, timeout.Token).ConfigureAwait(false);
                    var (packetKind, actionLabel) = DescribePacket(request.Command);
                    WriteLog("INFO", $"[GÓI TIN ĐẾN #{connId}] Client {remoteEndPoint} gửi {packetKind} ({requestBytes} bytes) -> Xử lý: {actionLabel}.");
                    var restore = request.Command == "TV1_BACKUP_RESTORE";
                    var import = request.Command is "TV1_READER_IMPORT_PREVIEW" or "TV1_READER_IMPORT_COMMIT";
                    timeout.CancelAfter(restore ? TimeSpan.FromMinutes(10) : import ? TimeSpan.FromMinutes(2) : TimeSpan.FromSeconds(15));
                    var timer = Stopwatch.StartNew();
                    TcpResponse response;
                    if (restore)
                    {
                        using var lease = await maintenance.EnterMaintenanceAsync(timeout.Token).ConfigureAwait(false);
                        response = await DispatchAsync(request, timeout.Token).ConfigureAwait(false);
                    }
                    else
                    {
                        using var lease = await maintenance.EnterRequestAsync(timeout.Token).ConfigureAwait(false);
                        response = await DispatchAsync(request, timeout.Token).ConfigureAwait(false);
                    }
                    var responseBytes = await TcpProtocol.WriteWithSizeAsync(stream, response, timeout.Token).ConfigureAwait(false);
                    WriteLog(response.Success ? "INFO" : "WARN",
                        response.Success
                            ? $"[TRẢ KẾT QUẢ #{connId}] {Category(request.Command)}: thành công ({timer.ElapsedMilliseconds} ms) -> gửi phản hồi {responseBytes} bytes về {remoteEndPoint}."
                            : $"[TRẢ KẾT QUẢ #{connId}] {Category(request.Command)}: từ chối — {DescribeRejection(response)} ({timer.ElapsedMilliseconds} ms) -> gửi phản hồi {responseBytes} bytes về {remoteEndPoint}.");
                }
                catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { }
                catch (Exception e) when (e is IOException or SocketException or JsonException or OperationCanceledException)
                { WriteLog("WARN", $"[ĐÓNG #{connId}] Kết nối từ {remoteEndPoint} bị đóng hoặc hết hạn: {e.GetType().Name}"); }
                catch (Exception e)
                { WriteLog("ERROR", $"[LỖI #{connId}] Xử lý yêu cầu từ {remoteEndPoint} thất bại: {e.GetType().Name}"); }
                finally { slots.Release(); }
            }
        }

        async Task<TcpResponse> DispatchAsync(TcpRequest request, CancellationToken ct) =>
            request.Command?.StartsWith("TV2_", StringComparison.Ordinal) == true ? await catalog.HandleAsync(request, ct) :
            request.Command?.StartsWith("AUTH_", StringComparison.Ordinal) == true ? await authentication.HandleAsync(request, ct) :
            request.Command?.StartsWith("TV1_", StringComparison.Ordinal) == true ? await tv1.HandleAsync(request, ct) :
            request.Command?.StartsWith("TV3_", StringComparison.Ordinal) == true ? await circulation.HandleAsync(request, ct) :
            await health.HandleAsync(request, ct);
    }

    private static string Category(string? command) => command switch
    {
        "PING" => "Kiểm tra TCP",
        "DATABASE_HEALTH" => "Kiểm tra MySQL",
        "TV1_BACKUP_RESTORE" => "Phục hồi dữ liệu",
        _ when command?.StartsWith("AUTH_", StringComparison.Ordinal) == true => "Xác thực tài khoản",
        _ when command?.StartsWith("TV1_", StringComparison.Ordinal) == true => "Hệ thống / độc giả",
        _ when command?.StartsWith("TV2_", StringComparison.Ordinal) == true => "Biên mục / kho",
        _ when command?.StartsWith("TV3_", StringComparison.Ordinal) == true => "Phục vụ bạn đọc",
        _ => "Lệnh không được hỗ trợ"
    };

    private static (string PacketKind, string ActionLabel) DescribePacket(string? command) => command switch
    {
        "PING" => ("Gói tin chuỗi", "PING kiểm tra kết nối TCP"),
        "DATABASE_HEALTH" => ("Gói tin chuỗi", "Kiểm tra kết nối MySQL"),
        "AUTH_LOGIN" => ("Gói tin chuỗi", "Đăng nhập hệ thống"),
        "AUTH_LOGOUT" => ("Gói tin chuỗi", "Đăng xuất phiên làm việc"),
        "AUTH_CHANGE_PASSWORD" => ("Gói tin chuỗi", "Đổi mật khẩu tài khoản"),
        "AUTH_ACCOUNTS_LIST" or "AUTH_READER_PROFILES" or "AUTH_ACCOUNT_PROVISION" or "AUTH_ACCOUNT_LOCK" or "AUTH_ACCOUNT_UNLOCK"
            => ("Gói tin chuỗi", "Quản lý tài khoản người dùng"),
        "TV1_READER_IMPORT_PREVIEW" or "TV1_READER_IMPORT_COMMIT"
            => ("Gói tin tệp", "Tệp danh sách độc giả (Excel/CSV)"),
        "TV1_BACKUP_CREATE" or "TV1_BACKUP_RESTORE"
            => ("Gói tin tệp", "Tệp sao lưu / phục hồi CSDL"),
        "TV2_FILE_WRITE" or "TV2_FILE_READ" or "TV2_FILE_BEGIN" or "TV2_FILE_FINISH"
            => ("Gói tin tệp", "Tệp PDF đính kèm đồ án / luận văn"),
        _ when command?.StartsWith("TV1_", StringComparison.Ordinal) == true => ("Gói tin chuỗi", "Nghiệp vụ hệ thống / độc giả"),
        _ when command?.StartsWith("TV2_", StringComparison.Ordinal) == true => ("Gói tin chuỗi", "Nghiệp vụ biên mục / tra cứu sách / kho"),
        _ when command?.StartsWith("TV3_", StringComparison.Ordinal) == true => ("Gói tin chuỗi", "Nghiệp vụ phục vụ bạn đọc (mượn/trả/đặt trước/phạt)"),
        _ => ("Gói tin chuỗi", "Lệnh không xác định")
    };

    private static string[] GetLocalIpv4Addresses()
    {
        try
        {
            return System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up
                    && n.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Where(u => u.Address.AddressFamily == AddressFamily.InterNetwork)
                .Select(u => u.Address.ToString())
                .Distinct()
                .ToArray();
        }
        catch { return []; }
    }

    private static string DescribeRejection(TcpResponse response)
    {
        if (response.ErrorNumber is int dbError)
        {
            return dbError switch
            {
                1062 => "Dữ liệu bị trùng hoặc đã được ghi nhận (#1062)",
                1452 => "Dữ liệu tham chiếu không tồn tại (#1452)",
                1644 => "CSDL từ chối theo quy tắc nghiệp vụ (#1644)",
                1205 or 1213 => $"Xung đột khóa dữ liệu đồng thời (#{dbError})",
                3819 => "Dữ liệu vi phạm ràng buộc CSDL (#3819)",
                _ => $"Lỗi truy vấn CSDL (#{dbError})"
            };
        }

        var err = response.Error ?? "";
        if (err.Contains("hết hạn", StringComparison.OrdinalIgnoreCase)
            || err.Contains("Cần đăng nhập", StringComparison.OrdinalIgnoreCase)
            || err.Contains("Chưa có phiên", StringComparison.OrdinalIgnoreCase))
            return "Phiên đăng nhập hết hạn hoặc chưa đăng nhập lại";
        if (err.Contains("Tên đăng nhập hoặc mật khẩu", StringComparison.OrdinalIgnoreCase))
            return "Sai tên đăng nhập hoặc mật khẩu";
        if (err.Contains("Mật khẩu hiện tại", StringComparison.OrdinalIgnoreCase))
            return "Mật khẩu hiện tại không đúng";
        if (err.Contains("đã khóa", StringComparison.OrdinalIgnoreCase)
            || err.Contains("đã bị khóa", StringComparison.OrdinalIgnoreCase))
            return "Tài khoản đã bị khóa hoặc không tồn tại";
        if (err.Contains("quyền", StringComparison.OrdinalIgnoreCase)
            || err.Contains("Chỉ Quản", StringComparison.OrdinalIgnoreCase)
            || err.Contains("Chỉ Biên", StringComparison.OrdinalIgnoreCase))
            return "Tài khoản không đủ quyền thực hiện chức năng";
        if (err.Contains("không được hỗ trợ", StringComparison.OrdinalIgnoreCase)
            || err.Contains("chưa được hỗ trợ", StringComparison.OrdinalIgnoreCase))
            return "Yêu cầu không được máy chủ hỗ trợ";
        if (err.Contains("vượt giới hạn", StringComparison.OrdinalIgnoreCase)
            || err.Contains("tải tệp", StringComparison.OrdinalIgnoreCase))
            return "Kích thước phản hồi hoặc tệp không hợp lệ";
        return "Dữ liệu hoặc điều kiện nghiệp vụ không hợp lệ";
    }

    private void WriteLog(string level, string message)
    {
        if (Log is not { } subscribers) return;
        foreach (Action<ServerLogEntry> subscriber in subscribers.GetInvocationList())
            try { subscriber(new(DateTimeOffset.Now, level, message)); } catch { /* A log viewer must not stop TCP. */ }
    }

    private void NotifyState(bool running)
    {
        if (RunningChanged is not { } subscribers) return;
        foreach (Action<bool> subscriber in subscribers.GetInvocationList())
            try { subscriber(running); } catch { /* A viewer must not stop TCP. */ }
    }
}
