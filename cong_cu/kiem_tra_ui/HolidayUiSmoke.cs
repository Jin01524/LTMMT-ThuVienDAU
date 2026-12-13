using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using ThuVienDAU.Forms;
using ThuVienDAU.Models;
using ThuVienDAU.Presentation;
using ThuVienDAU.Protocol;
using ThuVienDAU.Services;

internal static class HolidayUiSmoke
{
    public static void Run(string output)
    {
        Directory.CreateDirectory(output);
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.local.json");
        var old = File.Exists(path) ? File.ReadAllBytes(path) : null;
        var document = JsonNode.Parse(File.ReadAllText("csdl/Cau_hinh_du_an.json"))!.AsObject();
        document["NgayLeTetMienPhat"] = new JsonArray();
        document["DaXacNhanLichMienPhat"] = false;
        int version = 1;
        var requests = new ConcurrentQueue<TcpRequest>();
        var logs = new List<string>();
        using var cancellation = new CancellationTokenSource();
        var fixture = Task.Run(async () =>
        {
            try
            {
                while (!cancellation.IsCancellationRequested)
                {
                    using var connection = await listener.AcceptTcpClientAsync(cancellation.Token);
                    var stream = connection.GetStream();
                    var request = await TcpProtocol.ReadAsync<TcpRequest>(stream, cancellation.Token);
                    requests.Enqueue(request);
                    Console.WriteLine("FIXTURE " + request.Command);
                    Require(request.SessionToken == "holiday-ui-session", "Wrong UI session token");
                    if (request.Command == "TV1_AUDIT")
                    {
                        await TcpProtocol.WriteAsync(stream, new TcpResponse(1, request.RequestId, true, JsonSerializer.SerializeToElement(Array.Empty<AuditLogEntry>(), TcpProtocol.Json)), cancellation.Token);
                        continue;
                    }
                    if (request.Command == "TV1_HOLIDAY_SAVE")
                    {
                        var update = request.Payload!.Value.Deserialize<HolidayCalendarUpdate>(TcpProtocol.Json)!;
                        Require(update.Revision == "calendar-" + version, "UI did not retain current revision");
                        document["NgayLeTetMienPhat"] = new JsonArray(update.Dates.Select(d => (JsonNode?)JsonValue.Create(d)).ToArray());
                        document["DaXacNhanLichMienPhat"] = update.Confirmed;
                        version++;
                    }
                    else Require(request.Command == "TV1_CONFIGURATION", "Unexpected UI command " + request.Command);
                    var data = new SystemConfigurationInfo(document.ToJsonString(), Array.Empty<string>(), "calendar-" + version);
                    await TcpProtocol.WriteAsync(stream, new TcpResponse(1, request.RequestId, true, JsonSerializer.SerializeToElement(data, TcpProtocol.Json)), cancellation.Token);
                }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        });
        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(new { Server = new { Host = "127.0.0.1", Port = port, TimeoutSeconds = 3 } }));
            var context = new SessionContext();
            context.Set(new SessionInfo("holiday-ui-session", 1, null, "fixture", "QUAN_LY_THU_VIEN", "Quản lý kiểm thử"));
            var transport = new TcpCommandClient();
            using var main = new MainForm(new AuthenticationService(transport), context, new ReaderDirectoryService(transport), new SystemAdministrationClientService(transport), new ReaderReportClientService(transport), new ReaderImportClientService(transport), new DatabaseBackupClientService(transport));
            main.StartPosition = FormStartPosition.Manual;
            main.Location = new Point(-20000, -20000);
            main.Show(); main.Navigate("settings");
            var page = (SystemAdministrationForm)main.Shell.ActivePage!;
            var grid = Field<DataGridView>(page, "holidayGrid");
            var confirmed = Field<CheckBox>(page, "holidayConfirmed");
            Pump(() => Field<string>(page, "holidayRevision") == "calendar-1", fixture);
            var settingsTabs = UiTheme.Descendants(page).OfType<TabControl>().Single(t => t.Name == "settingsTabs");
            settingsTabs.SelectedIndex = 1;
            Application.DoEvents();
            Check(grid.Rows.Count == 0 && !confirmed.Checked, "manager loads actual settings controls over framed TCP");
            Field<DateTimePicker>(page, "holidayFrom").Value = new DateTime(2026, 2, 16);
            Field<DateTimePicker>(page, "holidayTo").Value = new DateTime(2026, 2, 20);
            Button Find(string title) => UiTheme.Descendants(page).OfType<Button>().Single(b => b.Text == title);
            Find("Thêm khoảng ngày").PerformClick(); Find("Thêm khoảng ngày").PerformClick();
            Check(grid.Rows.Count == 5, "date range includes both endpoints and repeated addition has no duplicates");
            confirmed.Checked = true;
            grid.Rows[0].Selected = true; grid.Rows[1].Selected = true;
            Find("Xóa ngày đã chọn").PerformClick();
            Check(grid.Rows.Count == 3 && !confirmed.Checked, "removing selected days requires calendar confirmation again");

            using var dialogs = new System.Windows.Forms.Timer { Interval = 30 };
            var titles = new List<string>();
            var seenDialogs = new HashSet<Form>();
            dialogs.Tick += (_, _) =>
            {
                foreach (var form in Application.OpenForms.Cast<Form>().Where(f => f.Modal).ToArray())
                {
                    if (seenDialogs.Add(form)) titles.Add(form.Text);
                    Require(form.Text == "Đã lưu lịch lễ/Tết", "Unexpected UI error " + form.Text + ": " + string.Join(" | ", UiTheme.Descendants(form).OfType<Label>().Select(l => l.Text)));
                    form.DialogResult = DialogResult.OK;
                }
            };
            dialogs.Start();
            Find("Lưu cấu hình").PerformClick();
            Pump(() => version == 2 && Find("Lưu cấu hình").Enabled && titles.Count == 1, fixture);
            Check(!requests.Last(r => r.Command == "TV1_HOLIDAY_SAVE").Payload!.Value.GetProperty("confirmed").GetBoolean(), "draft save remains unconfirmed");
            confirmed.Checked = true;
            Find("Lưu cấu hình").PerformClick();
            Pump(() => version == 3 && Find("Lưu cấu hình").Enabled && titles.Count == 2, fixture);
            var saved = requests.Last(r => r.Command == "TV1_HOLIDAY_SAVE").Payload!.Value;
            Check(saved.GetProperty("dates").EnumerateArray().Select(d => d.GetString()).SequenceEqual(new[] { "2026-02-18", "2026-02-19", "2026-02-20" }) && saved.GetProperty("confirmed").GetBoolean(), "save sends exact ISO dates, confirmation and latest revision");
            Find("Tải lại lịch").PerformClick();
            Pump(() => requests.Count(r => r.Command == "TV1_CONFIGURATION") == 2 && Find("Tải lại lịch").Enabled, fixture);
            Check(grid.Rows.Count == 3 && confirmed.Checked, "reload retains server-confirmed dates");
            foreach (var size in new[] { new Size(1366, 768), new Size(1120, 700) })
            {
                main.ClientSize = size;
                Application.DoEvents(); main.PerformLayout(); Application.DoEvents();
                Require(!UiTheme.Descendants(page).OfType<Panel>().Any(p => p.Name == "PageScroll" && p.HorizontalScroll.Visible), "Holiday page has horizontal overflow");
                Program.Capture(main.Shell, Path.Combine(output, $"settings-{size.Width}.png"));
            }
            Check(true, "settings page renders at 1366 and 1120 widths without horizontal overflow");
            main.Navigate("audit");
            Application.DoEvents();
            var auditPage = (SystemAdministrationForm)main.Shell.ActivePage!;
            Check(!UiTheme.Descendants(auditPage).OfType<Button>().Any(b => b.Text == "Lưu cấu hình") && Field<DataGridView>(auditPage, "auditGrid").Visible,
                "audit route retains its own grid without calendar actions leaking into page");
            main.Hide();
            File.WriteAllLines(Path.Combine(output, "results.txt"), logs);
            void Check(bool ok, string label) { Require(ok, label); logs.Add("PASS " + label); Console.WriteLine(logs[^1]); }
        }
        finally
        {
            cancellation.Cancel(); listener.Stop();
            try { fixture.GetAwaiter().GetResult(); }
            finally { if (old is null) File.Delete(path); else File.WriteAllBytes(path, old); }
        }
    }

    private static T Field<T>(object source, string name) => (T)source.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(source)!;
    private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    private static void Pump(Func<bool> done, Task fixture)
    {
        var limit = DateTime.UtcNow.AddSeconds(10);
        while (!done())
        {
            if (fixture.IsFaulted) fixture.GetAwaiter().GetResult();
            if (DateTime.UtcNow > limit) throw new TimeoutException("Holiday UI interaction timed out");
            Application.DoEvents(); Thread.Sleep(10);
        }
        Application.DoEvents();
    }
}
