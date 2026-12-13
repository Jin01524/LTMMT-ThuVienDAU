using System.Collections.Concurrent;
using System.ComponentModel;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using ThuVienDAU.Catalog;
using ThuVienDAU.Circulation;
using ThuVienDAU.Circulation.BC03;
using ThuVienDAU.Circulation.LT01;
using ThuVienDAU.Circulation.LT02;
using ThuVienDAU.Circulation.LT03;
using ThuVienDAU.Circulation.LT04;
using ThuVienDAU.Circulation.PD01;
using ThuVienDAU.Circulation.PH01;
using ThuVienDAU.Circulation.VP01;
using ThuVienDAU.Circulation.VP02;
using ThuVienDAU.Circulation.VP03;
using ThuVienDAU.Forms;
using ThuVienDAU.Models;
using ThuVienDAU.Presentation;
using ThuVienDAU.Protocol;
using ThuVienDAU.Services;

internal static class WorkspaceRefreshAndCopyChecks
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    private static readonly HashSet<string> AllowedReadCommands =
    [
        "DATABASE_HEALTH",
        "AUTH_READER_ACCOUNTS",
        "AUTH_ACCOUNTS",
        "TV1_AUDIT",
        "TV1_BACKUP_LIST",
        "TV1_CONFIGURATION",
        "TV1_READER_IMPORT_PREVIEW",
        "TV1_READER_REPORT",
        "TV1_READER_SEARCH",
        "TV2_COPY_LIST",
        "TV2_COPY_LOOKUP",
        "TV2_COURSE_LIST",
        "TV2_DDC_LIST",
        "TV2_DISPOSAL_LIST",
        "TV2_LOCATION_LIST",
        "TV2_MAJOR_LIST",
        "TV2_MARC_GET",
        "TV2_PROJECT_GET",
        "TV2_PROJECT_LIST",
        "TV2_REPORT",
        "TV2_STOCK_DETAIL",
        "TV2_STOCK_LIST",
        "TV2_TITLE_LIST",
        "TV3_FEEDBACK_LIST",
        "TV3_HISTORY",
        "TV3_RENEW_LIST",
        "TV3_RESERVE_LIST",
        "TV3_RESERVE_TITLE_LOOKUP",
        "TV3_STATISTICS",
        "TV3_UNPAID",
        "TV3_VIOLATION_CANDIDATES",
        "TV3_VIOLATION_LIST",
        "TV3_VISITS"
    ];

    public static void Run(string output)
    {
        Directory.CreateDirectory(output);
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.local.json");
        var originalConfig = File.Exists(configPath) ? File.ReadAllBytes(configPath) : null;

        bool hadClipboardText = false;
        string? originalClipboardText = null;
        IDataObject? originalClipboardObject = null;
        try
        {
            hadClipboardText = Clipboard.ContainsText();
            if (hadClipboardText) originalClipboardText = Clipboard.GetText();
            else originalClipboardObject = Clipboard.GetDataObject();
        }
        catch { }

        var requests = new ConcurrentQueue<TcpRequest>();
        var logs = new List<string>();
        var configJson = JsonNode.Parse(File.ReadAllText("csdl/Cau_hinh_du_an.json"))!.AsObject();
        configJson["NgayLeTetMienPhat"] = new JsonArray("2026-02-17");
        configJson["DaXacNhanLichMienPhat"] = true;

        var marcItem = new MarcItem(101, "00000nam a2200000   4500", MarcEditorCodec.Encode(new[]
        {
            new MarcLine { Nhom = 1, NhanTruong = "008", MaTruongCon = "", ChiThi1 = " ", ChiThi2 = " ", NoiDung = new string(' ', 40) },
            new MarcLine { Nhom = 2, NhanTruong = "245", NoiDung = "Kiến trúc mạng máy tính" }
        }), 1, PhienBanHoSo: 1);

        var readersData = new[]
        {
            new ReaderProfile(1, "00235122", "Nguyễn Văn Ánh — ĐÀ NẴNG", "SINH_VIEN", "CNTT", "KTPM", "HOAT_DONG", true, null, null, 0, 0),
            new ReaderProfile(2, "00998877", "Trần Thị Minh Thư", "GIANG_VIEN", null, "", "HOAT_DONG", true, null, null, 1, 0)
        };

        TaskCompletionSource<bool>? delayGate = null;
        string? delayedCommand = null;

        bool return45Titles = false;
        bool returnManyDdc = false;
        bool allowReaderEditCommand = false;
        bool allowPasswordChangeCommand = false;
        bool allowStudyBorrowCommand = false;
        bool allowStudyReserveCommand = false;
        bool allowOpeningHoursCommand = false;
        bool allowBorrowRulesCommand = false;
        bool allowViolationCreateCommand = false;
        Action<Form>? customModalHandler = null;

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
                    Require(AllowedReadCommands.Contains(request.Command)
                        || allowReaderEditCommand && request.Command is "TV1_READER_FORM_OPTIONS" or "TV1_READER_UPDATE"
                        || allowPasswordChangeCommand && request.Command == "AUTH_CHANGE_PASSWORD"
                        || allowStudyBorrowCommand && request.Command is "TV3_READER_LOOKUP" or "TV3_COPY_LOOKUP" or "TV3_BORROW" or "TV3_RECEIPT"
                        || allowStudyReserveCommand && request.Command is "TV3_RESERVE_CREATE" or "TV3_RESERVE_CONFIRM_LOAN" or "TV3_RESERVE_CANCEL"
                        || allowOpeningHoursCommand && request.Command == "TV1_OPENING_HOURS_SAVE"
                        || allowBorrowRulesCommand && request.Command == "TV1_BORROW_RULES_SAVE"
                        || allowViolationCreateCommand && request.Command == "TV3_VIOLATION_CREATE",
                        "Write or unexpected command sent during refresh/copy test: " + request.Command);

                    if (delayedCommand == request.Command && delayGate is { } gate)
                    {
                        await gate.Task.WaitAsync(cancellation.Token);
                    }

                    object? data = BuildFixturePayload(request, configJson, marcItem, readersData, return45Titles, returnManyDdc);
                    var element = data is null ? (JsonElement?)null : JsonSerializer.SerializeToElement(data, TcpProtocol.Json);
                    await TcpProtocol.WriteAsync(stream, new TcpResponse(TcpProtocol.Version, request.RequestId, true, element), cancellation.Token);
                }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        });

        try
        {
            File.WriteAllText(configPath, JsonSerializer.Serialize(new { Server = new { Host = "127.0.0.1", Port = port, TimeoutSeconds = 4 } }));
            var transport = new TcpCommandClient();
            var context = new SessionContext();
            var baseSession = new SessionInfo("workspace-refresh-session", 1, 1, "fixture", "QUAN_LY_THU_VIEN", "Quản lý kiểm thử");
            context.Set(baseSession);

            using var main = new MainForm(
                new AuthenticationService(transport),
                context,
                new ReaderDirectoryService(transport),
                new SystemAdministrationClientService(transport),
                new ReaderReportClientService(transport),
                new ReaderImportClientService(transport),
                new DatabaseBackupClientService(transport));
            _ = Activator.CreateInstance(typeof(MainForm).Assembly.GetType("ThuVienDAU.Controllers.MainController")!,
                main, new DatabaseHealthService(transport));

            var dialogChoices = new Queue<DialogResult>();
            var dialogTitles = new List<string>();
            var seenDialogs = new HashSet<Form>();
            using var dialogTimer = new System.Windows.Forms.Timer { Interval = 25 };
            dialogTimer.Tick += (_, _) =>
            {
                foreach (var modal in Application.OpenForms.Cast<Form>().Where(f => f.Modal).ToArray())
                {
                    if (customModalHandler is not null && modal.GetType().Name is "ReaderEditDialog" or "CatalogEditor" or "ChangePasswordDialog")
                    {
                        if (seenDialogs.Add(modal))
                        {
                            dialogTitles.Add(modal.Text);
                            customModalHandler(modal);
                        }
                        continue;
                    }
                    if (seenDialogs.Add(modal)) dialogTitles.Add(modal.Text);
                    modal.DialogResult = dialogChoices.Count > 0 ? dialogChoices.Dequeue() : DialogResult.OK;
                }
            };
            dialogTimer.Start();

            Exception? failure = null;
            main.StartPosition = FormStartPosition.Manual;
            main.Location = new Point(-20000, -20000);
            main.Shown += (_, _) =>
            {
                try
                {
                    RunSuite();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
                finally
                {
                    dialogTimer.Stop();
                    if (!main.IsDisposed) main.Close();
                }
            };
            Application.Run(main);
            if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            return;

            void RunSuite()
            {

            void Pump(Func<bool> done, Task fixtureTask)
                => PumpWithDiag(done, fixtureTask, () => $"cmds={requests.Count}:[{string.Join(",", requests.Skip(Math.Max(0, requests.Count - 6)).Select(r => r.Command))}] dialogs=[{string.Join(",", dialogTitles)}]");

            void Check(bool condition, string message)
            {
                Require(condition, message);
                logs.Add("PASS " + message);
                Console.WriteLine(logs[^1]);
            }

            // 1. Header button, icon pixels, and multi-resolution layout checks
            var refreshBtn = UiTheme.Descendants(main.Shell).OfType<Button>().Single(b => b.Name == "WorkspaceRefreshButton");
            var settingsBtn = UiTheme.Descendants(main.Shell).OfType<Button>().Single(b => b.Name == "WorkspaceSettingsButton");
            Check(refreshBtn.Visible && refreshBtn.AccessibleName == "Làm mới" && Equals(refreshBtn.Tag, "ui-refresh")
                && refreshBtn.Image is not null && refreshBtn.Width >= UiTheme.Px(40) && refreshBtn.Height >= UiTheme.Px(40)
                && settingsBtn.Visible && settingsBtn.Text == "Cài đặt",
                "header exposes shared refresh icon button and Cài đặt button");

            foreach (var size in new[] { new Size(1366, 768), new Size(1120, 700), new Size(1000, 650) })
            {
                main.ClientSize = size;
                main.ShowLogin(baseSession with { Role = "QUAN_LY_THU_VIEN", DisplayName = "Nguyễn Hoàng Minh Anh" });
                main.Navigate("circulation-report");
                Application.DoEvents();
                main.PerformLayout();
                Application.DoEvents();

                var headerControls = UiTheme.Descendants(main.Shell)
                    .Where(c => c.Name is "WorkspaceRefreshButton" or "WorkspaceSettingsButton" || (c is Label or Button && c.Parent == refreshBtn.Parent))
                    .ToArray();
                var titleLabel = headerControls.OfType<Label>().First(l => l.Text == "Báo cáo phục vụ bạn đọc");
                var breadcrumbLabel = headerControls.OfType<Label>().First(l => l.Text == "BÁO CÁO");
                var hasConnectionText = headerControls.OfType<Label>().Any(l => l.Text.Contains("Chưa kiểm tra") || l.Text.Contains("Đã kết nối") || l.Text.Contains("Cần kiểm tra"));
                var userLabel = headerControls.OfType<Label>().First(l => l.Text == "Nguyễn Hoàng Minh Anh");
                var logoutButton = headerControls.OfType<Button>().First(b => b.Text == "Đăng xuất");

                Check(!hasConnectionText
                    && titleLabel.Right <= refreshBtn.Left && breadcrumbLabel.Right <= refreshBtn.Left
                    && refreshBtn.Right <= userLabel.Left && userLabel.Right <= settingsBtn.Left
                    && settingsBtn.Right <= logoutButton.Left,
                    $"header hides connection status and positions Cài đặt left of Đăng xuất without overlap at {size.Width}x{size.Height} (header={refreshBtn.Parent!.Width}, title={titleLabel.Bounds}, refresh={refreshBtn.Bounds}, user={userLabel.Bounds}, settings={settingsBtn.Bounds}, logout={logoutButton.Bounds})");

                var shotPath = Path.Combine(output, $"header-{size.Width}x{size.Height}.png");
                Program.Capture(main.Shell, shotPath);
                using var bmp = new Bitmap(shotPath);
                var btnTopLeft = main.Shell.PointToClient(refreshBtn.PointToScreen(Point.Empty));
                int redIconPixels = 0;
                for (int y = btnTopLeft.Y + 4; y < btnTopLeft.Y + refreshBtn.Height - 4; y++)
                    for (int x = btnTopLeft.X + 4; x < btnTopLeft.X + refreshBtn.Width - 4; x++)
                    {
                        var px = bmp.GetPixel(x, y);
                        if (px.R > 130 && px.R - px.G > 40 && px.R - px.B > 40) redIconPixels++;
                    }
                Check(redIconPixels >= 15, $"refresh button paints visible red icon pixels at {size.Width}x{size.Height} ({redIconPixels} px)");
            }

            main.ClientSize = new Size(1366, 768);

            // 2. Verify all openable routes across roles: handler/fallback, read-only TCP, F5 parity, and role guard
            var autoLoadRoutes = new HashSet<string>
            {
                "readers", "titles", "ddc", "copies", "projects", "locations", "inventory", "disposal", "stock-report",
                "reader-accounts", "provision", "settings", "audit", "backup",
                "reserve", "renew", "history", "violations", "collection", "void-violation", "room", "feedback", "circulation-report"
            };
            var testedRoutes = new HashSet<string>();
            foreach (var role in new[] { "QUAN_LY_THU_VIEN", "THU_THU", "BIEN_MUC", "QUAN_TRI", "DOC_GIA" })
            {
                main.ShowLogin(baseSession with { Role = role, ReaderId = 1 });
                foreach (var route in WorkspaceRoutes.AllRoutes.Where(r => WorkspaceRoutes.CanUse(r.Id, role)).Select(r => r.Id))
                {
                    if (!testedRoutes.Add(route)) continue;
                    int preNavCount = requests.Count;
                    main.Navigate(route);
                    Pump(() => main.Shell.CurrentRoute == route, fixture);
                    var page = (StyledForm)main.Shell.ActivePage!;
                    if (autoLoadRoutes.Contains(route))
                        Pump(() => requests.Count > preNavCount && page.Enabled && !page.UseWaitCursor, fixture);
                    else
                        Application.DoEvents();

                    if (route is not ("home" or "help" or "connection"))
                        Check(page.CanRefreshWorkspace, $"route '{route}' registers workspace refresh handler");

                    if (route is "home" or "help")
                    {
                        var beforePage = main.Shell.ActivePage;
                        refreshBtn.PerformClick();
                        Pump(() => !ReferenceEquals(main.Shell.ActivePage, beforePage), fixture);
                        Check(main.Shell.ActivePage is not null && !main.Shell.ActivePage.IsDisposed, $"fallback reload recreates '{route}'");
                    }
                    else if (route == "connection")
                    {
                        int beforeHealth = requests.Count(r => r.Command == "DATABASE_HEALTH");
                        refreshBtn.PerformClick();
                        Pump(() => requests.Count(r => r.Command == "DATABASE_HEALTH") == beforeHealth + 1 && dialogTitles.Contains("Kiểm tra kết nối"), fixture);
                        Check(true, "connection route refresh runs DATABASE_HEALTH via MainController");
                    }
                    else if (route is "ddc" or "titles" or "copies" or "locations" or "inventory" or "disposal" or "stock-report"
                        or "reader-accounts" or "provision" or "reader-report" or "settings" or "audit" or "backup"
                        or "reserve" or "renew" or "history" or "violations" or "collection" or "void-violation" or "room" or "feedback" or "circulation-report")
                    {
                        var beforeCount = requests.Count;
                        refreshBtn.PerformClick();
                        Pump(() => requests.Count > beforeCount && refreshBtn.Enabled && page.Enabled && !page.UseWaitCursor, fixture);
                        // Also test F5 key on a representative set of routes
                        if (route is "settings" or "audit" or "stock-report" or "history")
                        {
                            var beforeF5 = requests.Count;
                            InvokeF5(main);
                            Pump(() => requests.Count > beforeF5 && refreshBtn.Enabled && page.Enabled && !page.UseWaitCursor, fixture);
                        }
                    }
                }
            }
            Check(true, $"all {testedRoutes.Count} role-accessible routes support shared refresh button / F5 with read-only TCP commands");

            // 3. Verify role guard: manager can open void-violation, hidden service route cannot be opened
            main.ShowLogin(baseSession with { Role = "QUAN_LY_THU_VIEN" });
            main.Navigate("void-violation");
            Pump(() => refreshBtn.Enabled, fixture);
            Check(main.Shell.CurrentRoute == "void-violation", "manager can open void-violation route directly");
            main.Navigate("borrow");
            Check(main.Shell.CurrentRoute == "void-violation", "manager still cannot open hidden borrow route");

            // 4. Verify filter preservation + import preview-only + no duplicate request on rapid clicks + busy guard
            main.ShowLogin(baseSession with { Role = "QUAN_LY_THU_VIEN" });
            int preReadersOpen = requests.Count(r => r.Command == "TV1_READER_SEARCH");
            main.Navigate("readers");
            var readerForm = (ReaderDirectoryForm)main.Shell.ActivePage!;
            Pump(() => requests.Count(r => r.Command == "TV1_READER_SEARCH") == preReadersOpen + 1
                && Field<DataGridView>(readerForm, "grid").Rows.Count == 2, fixture);
            Check(true, "readers screen auto-loads reader list on open by default");
            Field<TextBox>(readerForm, "searchBox").Text = "Nguyễn";
            delayGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            delayedCommand = "TV1_READER_SEARCH";
            int searchBefore = requests.Count(r => r.Command == "TV1_READER_SEARCH");
            refreshBtn.PerformClick();
            refreshBtn.PerformClick();
            InvokeF5(main);
            Application.DoEvents();
            Check(!refreshBtn.Enabled, "refresh button disables while request is in flight");
            delayGate.SetResult(true);
            delayedCommand = null;
            Pump(() => refreshBtn.Enabled && Field<DataGridView>(readerForm, "grid").Rows.Count == 2, fixture);
            int searchAfter = requests.Count(r => r.Command == "TV1_READER_SEARCH");
            Check(searchAfter == searchBefore + 1 && Field<TextBox>(readerForm, "searchBox").Text == "Nguyễn",
                "rapid refresh clicks send exactly one TV1_READER_SEARCH and preserve search filter");

            // Verify busy page guard
            readerForm.UseWaitCursor = true;
            int beforeBusy = requests.Count;
            refreshBtn.PerformClick();
            Application.DoEvents();
            readerForm.UseWaitCursor = false;
            Check(requests.Count == beforeBusy, "refresh refuses to run while page reports busy (UseWaitCursor)");

            // Verify connection route blocks duplicate F5 while checking
            main.Navigate("connection");
            delayGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            delayedCommand = "DATABASE_HEALTH";
            int healthBefore = requests.Count(r => r.Command == "DATABASE_HEALTH");
            refreshBtn.PerformClick();
            Application.DoEvents();
            InvokeF5(main);
            Application.DoEvents();
            delayGate.SetResult(true);
            delayedCommand = null;
            Pump(() => requests.Count(r => r.Command == "DATABASE_HEALTH") == healthBefore + 1 && !main.Shell.ActivePage!.UseWaitCursor, fixture);
            Check(true, "connection route blocks duplicate F5 while connection check is still running");

            // Verify ReaderImportForm refresh sends TV1_READER_IMPORT_PREVIEW only (never COMMIT)
            main.Navigate("import");
            var importForm = (ReaderImportForm)main.Shell.ActivePage!;
            var sampleRows = new[] { new ReaderImportRow(2, "00235122", null, "Nguyễn Văn Ánh", "SINH_VIEN", "CNTT", "KTPM", "2023", "DANG_HOC", "anh@dau.edu.vn", "01/05/2004") };
            typeof(ReaderImportForm).GetField("previewCommand", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(importForm, new ReaderImportCommand("batch-refresh", sampleRows));
            int previewBefore = requests.Count(r => r.Command == "TV1_READER_IMPORT_PREVIEW");
            refreshBtn.PerformClick();
            Pump(() => requests.Count(r => r.Command == "TV1_READER_IMPORT_PREVIEW") == previewBefore + 1 && refreshBtn.Enabled, fixture);
            Check(!requests.Any(r => r.Command == "TV1_READER_IMPORT_COMMIT"), "import refresh runs preview only and never commits");

            // Verify DDC & CatalogList keep filter
            main.ShowLogin(baseSession with { Role = "BIEN_MUC" });
            main.Navigate("ddc");
            var ddcForm = (DdcForm)main.Shell.ActivePage!;
            var ddcTree = Field<TreeView>(ddcForm, "tree");
            var ddcSource = Field<TextBox>(ddcForm, "source");
            Pump(() => ddcTree.Nodes.Count == 1, fixture);
            Check(ddcTree.SelectedNode is null && ddcSource.Text == "",
                "DdcForm starts with no tree node selected and empty Nguồn tham khảo field");
            ddcTree.SelectedNode = ddcTree.Nodes[0];
            Check(ddcTree.SelectedNode is not null && Field<TextBox>(ddcForm, "code").Text == "700",
                "selecting DDC tree node populates editor");
            var outsideDdcMsg = new Message { HWnd = Field<TextBox>(ddcForm, "query").Handle, Msg = 0x0201 };
            Application.FilterMessage(ref outsideDdcMsg);
            Check(ddcTree.SelectedNode is null && Field<TextBox>(ddcForm, "code").Text == "" && ddcSource.Text == "",
                "clicking outside DDC tree clears selected node and resets Nguồn tham khảo to empty");
            Field<TextBox>(ddcForm, "query").Text = "700";
            int ddcBefore = requests.Count(r => r.Command == "TV2_DDC_LIST");
            refreshBtn.PerformClick();
            Pump(() => requests.Count(r => r.Command == "TV2_DDC_LIST") == ddcBefore + 1 && refreshBtn.Enabled, fixture);
            Check(Field<TextBox>(ddcForm, "query").Text == "700", "DDC refresh keeps query filter");

            // 5. Dirty confirmation tests (No keeps edits, Yes discards & reloads)
            // 5a. DDC dirty
            Field<TreeView>(ddcForm, "tree").SelectedNode = Field<TreeView>(ddcForm, "tree").Nodes[0];
            Field<TextBox>(ddcForm, "name").Text = "Tên đang sửa dở";
            dialogChoices.Enqueue(DialogResult.No);
            int ddcNoBefore = requests.Count(r => r.Command == "TV2_DDC_LIST");
            refreshBtn.PerformClick();
            Application.DoEvents();
            Check(Field<TextBox>(ddcForm, "name").Text == "Tên đang sửa dở" && requests.Count(r => r.Command == "TV2_DDC_LIST") == ddcNoBefore,
                "DDC dirty refresh No preserves unsaved name without server call");
            dialogChoices.Enqueue(DialogResult.Yes);
            refreshBtn.PerformClick();
            Pump(() => requests.Count(r => r.Command == "TV2_DDC_LIST") == ddcNoBefore + 1 && refreshBtn.Enabled, fixture);
            Check(Field<TextBox>(ddcForm, "name").Text == "Nghệ thuật", "DDC dirty refresh Yes reloads server data");

            // 5b. MARC dirty
            main.Navigate("marc");
            var marcForm = (MarcForm)main.Shell.ActivePage!;
            typeof(MarcForm).GetField("title", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(marcForm, new TitleItem(101, "Kiến trúc mạng máy tính", "SACH", "004", "DA_DOI_CHIEU", "Mục 004"));
            var loadMarc = (Task)typeof(MarcForm).GetMethod("LoadRecord", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(marcForm, null)!;
            Pump(() => loadMarc.IsCompleted, fixture);
            loadMarc.GetAwaiter().GetResult();
            Field<TextBox>(marcForm, "leader").Text = "00000nam a2200000   4599";
            dialogChoices.Enqueue(DialogResult.No);
            int marcBefore = requests.Count(r => r.Command == "TV2_MARC_GET");
            refreshBtn.PerformClick();
            Application.DoEvents();
            Check(Field<TextBox>(marcForm, "leader").Text.EndsWith("4599") && requests.Count(r => r.Command == "TV2_MARC_GET") == marcBefore,
                "MARC dirty refresh No keeps edited leader");
            dialogChoices.Enqueue(DialogResult.Yes);
            refreshBtn.PerformClick();
            Pump(() => requests.Count(r => r.Command == "TV2_MARC_GET") == marcBefore + 1 && refreshBtn.Enabled, fixture);
            Check(Field<TextBox>(marcForm, "leader").Text.EndsWith("4500"), "MARC dirty refresh Yes reloads MARC");

            // 5b-import. MarcForm import from ISO 2709 .txt file populates common + advanced fields
            var importMarcBtn = UiTheme.Descendants(marcForm).OfType<Button>().Single(b => b.Text == "Nhập từ file (.mrc/.txt)");
            Check(importMarcBtn.Visible && importMarcBtn.Enabled, "MarcForm exposes Nhập từ file (.mrc/.txt) button");
            var tempMarcPath = Path.Combine(Path.GetTempPath(), "marc-import-test-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                var isoFields = new (string Tag, byte[] Data)[]
                {
                    ("001", System.Text.Encoding.UTF8.GetBytes("01105978\u001E")),
                    ("005", System.Text.Encoding.UTF8.GetBytes("20260612120612.0\u001E")),
                    ("008", System.Text.Encoding.UTF8.GetBytes("251223s2025                  ||||||viesd\u001E")),
                    ("100", System.Text.Encoding.UTF8.GetBytes("1#\u001FaTrịnh Đặng Nguyên Hương\u001E")),
                    ("245", System.Text.Encoding.UTF8.GetBytes("10\u001FaTruyện thiếu nhi của Nguyễn Nhật Ánh\u001E")),
                    ("260", System.Text.Encoding.UTF8.GetBytes("##\u001FaH.\u001Fc2025\u001E"))
                };
                using (var fs = File.Create(tempMarcPath))
                {
                    fs.Write(new byte[] { 0xEF, 0xBB, 0xBF });
                    int baseAddr = 24 + isoFields.Length * 12 + 1;
                    int recLen = baseAddr + isoFields.Sum(f => f.Data.Length) + 1;
                    fs.Write(System.Text.Encoding.ASCII.GetBytes($"{recLen:D5}aam  22{baseAddr:D5}8a 4500"));
                    int off = 0;
                    foreach (var (t, d) in isoFields) { fs.Write(System.Text.Encoding.ASCII.GetBytes($"{t}{d.Length:D4}{off:D5}")); off += d.Length; }
                    fs.WriteByte(0x1E);
                    foreach (var (_, d) in isoFields) fs.Write(d);
                    fs.WriteByte(0x1D);
                }
                marcForm.ParseImportFile(tempMarcPath);
                Application.DoEvents();
                Check(UiTheme.Descendants(marcForm).OfType<TextBox>().Single(t => t.Name == "marc-245-a").Text == "Truyện thiếu nhi của Nguyễn Nhật Ánh"
                    && UiTheme.Descendants(marcForm).OfType<TextBox>().Single(t => t.Name == "marc-100-a").Text == "Trịnh Đặng Nguyên Hương"
                    && UiTheme.Descendants(marcForm).OfType<TextBox>().Single(t => t.Name == "marc-264-c").Text == "2025"
                    && UiTheme.Descendants(marcForm).OfType<TextBox>().Single(t => t.Name == "marc-008-").Text.StartsWith("251223s2025"),
                    "MarcForm ParseImportFile populates 245$a, 100$a, 260$c and 008 fields");
            }
            finally
            {
                if (File.Exists(tempMarcPath)) File.Delete(tempMarcPath);
            }

            // 5c. Project 2-tab lookup/entry + dirty + major/course dropdown menus (no "Chọn ngành" button)
            main.Navigate("projects");
            var projectForm = (ProjectForm)main.Shell.ActivePage!;
            var projCancelBtn = UiTheme.Descendants(projectForm).OfType<Button>().Single(b => b.Name == "projectCancelButton");
            var projBackBtn = UiTheme.Descendants(projectForm).OfType<Button>().Single(b => b.Name == "projectBackButton");
            var projNextBtn = UiTheme.Descendants(projectForm).OfType<Button>().Single(b => b.Name == "projectNextButton");
            var projSaveBtn = UiTheme.Descendants(projectForm).OfType<Button>().Single(b => b.Name == "projectSaveButton");
            var projTabs = UiTheme.Descendants(projectForm).OfType<TabControl>().Single(t => t.Name == "projectsTabs");
            var projListGrid = Field<DataGridView>(projectForm, "projectList");
            Pump(() => projListGrid.Rows.Count == 2 && refreshBtn.Enabled, fixture);
            Check(projTabs.SelectedIndex == 0 && projListGrid.CurrentRow is null && projListGrid.SelectedRows.Count == 0
                && !projCancelBtn.Visible && !projBackBtn.Visible && !projNextBtn.Visible && !projSaveBtn.Visible,
                "ProjectForm opens on Tra cứu tab with no row auto-selected by default and hidden wizard footer");
            projListGrid.CurrentCell = projListGrid.Rows[0].Cells[0];
            UiTheme.Descendants(projectForm).OfType<Button>().Single(b => b.Text == "Xem / sửa đề tài").PerformClick();
            Pump(() => projTabs.SelectedIndex == 1 && !projectForm.UseWaitCursor && refreshBtn.Enabled, fixture);
            Check(projTabs.SelectedIndex == 1 && projNextBtn.Visible,
                "ProjectForm 'Xem / sửa đề tài' loads selected project and switches to Nhập tab");
            Check(!UiTheme.Descendants(projectForm).OfType<Button>().Any(b => b.Text == "Chọn ngành"),
                "ProjectForm removes standalone 'Chọn ngành' button");
            var majorBox = Field<TextBox>(projectForm, "major");
            var courseBox = Field<TextBox>(projectForm, "course");
            Check(Equals(majorBox.Tag, "ui-dropdown") && Equals(courseBox.Tag, "ui-dropdown"),
                "ProjectForm major and course inputs are configured as dropdown boxes");
            var majorMenuCtrl = (ContextMenuStrip)typeof(ProjectForm).GetField("majorMenu", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(projectForm)!;
            var courseMenuCtrl = (ContextMenuStrip)typeof(ProjectForm).GetField("courseMenu", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(projectForm)!;
            typeof(Control).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(majorBox, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 8, 8, 0) });
            Pump(() => majorMenuCtrl.Visible, fixture);
            Check(majorMenuCtrl.Visible && !courseMenuCtrl.Visible,
                "clicking major box opens ONLY majorMenu (never jumps to courseMenu)");
            majorMenuCtrl.Items.OfType<ToolStripMenuItem>().Single(i => i.Text.Contains("7480201 · Công nghệ thông tin")).PerformClick();
            majorMenuCtrl.Close();
            Application.DoEvents();
            Check(majorBox.Text == "Công nghệ thông tin" && Field<string>(projectForm, "majorCode") == "7480201",
                "ProjectForm clicking major box selects major");

            typeof(Control).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(courseBox, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 8, 8, 0) });
            Pump(() => courseMenuCtrl.Visible, fixture);
            var courseTexts = courseMenuCtrl.Items.OfType<ToolStripMenuItem>().Select(i => i.Text).ToArray();
            Check(courseMenuCtrl.Visible && !majorMenuCtrl.Visible
                && courseTexts.SequenceEqual(new[] { "Khóa 24 (K24)", "Khóa 23 (K23)", "Khóa 22 (K22)" }),
                "clicking course box opens ONLY courseMenu with strictly student cohorts from server");
            courseMenuCtrl.Items.OfType<ToolStripMenuItem>().Single(i => i.Text.Contains("Khóa 24 (K24)")).PerformClick();
            courseMenuCtrl.Close();
            Application.DoEvents();
            Check(courseBox.Text == "K24", "ProjectForm clicking course box selects cohort");
            typeof(ProjectForm).GetField("item", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(projectForm, new ProjectItem(101, "CNTT", "K23", Array.Empty<ProjectMember>(), Array.Empty<AttachmentItem>(), 1));
            typeof(ProjectForm).GetMethod("Display", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(projectForm, null);
            Field<TextBox>(projectForm, "course").Text = "K24-SỬA";
            dialogChoices.Enqueue(DialogResult.No);
            int projBefore = requests.Count(r => r.Command == "TV2_PROJECT_GET");
            refreshBtn.PerformClick();
            Application.DoEvents();
            Check(Field<TextBox>(projectForm, "course").Text == "K24-SỬA" && requests.Count(r => r.Command == "TV2_PROJECT_GET") == projBefore,
                "Project dirty refresh No keeps edited course");
            dialogChoices.Enqueue(DialogResult.Yes);
            refreshBtn.PerformClick();
            Pump(() => requests.Count(r => r.Command == "TV2_PROJECT_GET") == projBefore + 1 && refreshBtn.Enabled, fixture);
            Check(Field<TextBox>(projectForm, "course").Text == "K23", "Project dirty refresh Yes reloads server data");

            // 5c-wizard. ProjectForm 3-step wizard progression & validation
            Check(projectForm.UiStep == 1 && !projBackBtn.Visible && projNextBtn.Visible && !projSaveBtn.Visible,
                "ProjectForm opens on Step 1 with Tiếp tục visible and Quay lại / Lưu hidden");
            projNextBtn.PerformClick();
            Application.DoEvents();
            Check(projectForm.UiStep == 2 && projBackBtn.Visible && projNextBtn.Visible && !projSaveBtn.Visible,
                "ProjectForm advances from Step 1 to Step 2 when Step 1 fields are complete");
            projNextBtn.PerformClick(); // Should warn because members list is empty
            Application.DoEvents();
            Check(projectForm.UiStep == 2, "ProjectForm stays on Step 2 when no member has been added yet");
            var projPeople = (BindingList<ProjectMember>)typeof(ProjectForm).GetField("people", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(projectForm)!;
            projPeople.Add(new ProjectMember(1, "THUC_HIEN", "Nguyễn Văn Ánh", "2351220001"));
            var projMembersGrid = Field<DataGridView>(projectForm, "members");
            projNextBtn.PerformClick();
            Application.DoEvents();
            Check(projectForm.UiStep == 3 && projBackBtn.Visible && !projNextBtn.Visible && projSaveBtn.Visible,
                "ProjectForm advances to Step 3 with Quay lại and Lưu hồ sơ đề tài visible");
            projBackBtn.PerformClick();
            Application.DoEvents();
            Check(projectForm.UiStep == 2 && projNextBtn.Visible && !projSaveBtn.Visible && projMembersGrid.Rows.Count == 1,
                "ProjectForm Quay lại returns cleanly from Step 3 to Step 2 and retains members");
            projBackBtn.PerformClick();
            Application.DoEvents();
            Check(projectForm.UiStep == 1 && projCancelBtn.Visible && !projBackBtn.Visible && projNextBtn.Visible
                && !string.IsNullOrWhiteSpace(majorBox.Text) && courseBox.Text == "K23",
                "ProjectForm Quay lại returns cleanly from Step 2 to Step 1 and retains major/course");
            dialogChoices.Enqueue(DialogResult.Yes);
            projCancelBtn.PerformClick();
            Application.DoEvents();
            Check(projTabs.SelectedIndex == 0 && projectForm.UiStep == 1 && !projCancelBtn.Visible && Field<ProjectItem?>(projectForm, "item") is null,
                "ProjectForm Hủy confirms dirty cancel, clears entry, and returns to Tra cứu tab");

            // 5d. SystemAdministrationForm holidayDirty
            main.ShowLogin(baseSession with { Role = "QUAN_LY_THU_VIEN" });
            main.Navigate("settings");
            var sysForm = (SystemAdministrationForm)main.Shell.ActivePage!;
            Pump(() => Field<string>(sysForm, "holidayRevision") == "cal-1", fixture);
            Field<CheckBox>(sysForm, "holidayConfirmed").Checked = false;
            dialogChoices.Enqueue(DialogResult.No);
            int cfgBefore = requests.Count(r => r.Command == "TV1_CONFIGURATION");
            refreshBtn.PerformClick();
            Application.DoEvents();
            Check(!Field<CheckBox>(sysForm, "holidayConfirmed").Checked && requests.Count(r => r.Command == "TV1_CONFIGURATION") == cfgBefore,
                "Holiday dirty refresh No preserves unsaved checkbox change");
            dialogChoices.Enqueue(DialogResult.Yes);
            refreshBtn.PerformClick();
            Pump(() => requests.Count(r => r.Command == "TV1_CONFIGURATION") == cfgBefore + 1 && refreshBtn.Enabled, fixture);
            Check(Field<CheckBox>(sysForm, "holidayConfirmed").Checked, "Holiday dirty refresh Yes reloads confirmed calendar");

            // 5e. Librarian dirty checks: Borrow, Return, Renew, ViolationCalc, FineReceipt
            main.ShowLogin(baseSession with { Role = "THU_THU" });
            main.Navigate("borrow");
            var borrowForm = (BorrowForm)main.Shell.ActivePage!;
            Field<TextBox>(borrowForm, "_txtReaderCode").Text = "00235122";
            dialogChoices.Enqueue(DialogResult.No);
            refreshBtn.PerformClick();
            Application.DoEvents();
            Check(Field<TextBox>(borrowForm, "_txtReaderCode").Text == "00235122", "Borrow dirty refresh No preserves reader code");
            dialogChoices.Enqueue(DialogResult.Yes);
            refreshBtn.PerformClick();
            Pump(() => Field<TextBox>(borrowForm, "_txtReaderCode").Text == "" && refreshBtn.Enabled, fixture);
            Check(true, "Borrow dirty refresh Yes clears form");

            main.Navigate("return");
            var returnForm = (ReturnForm)main.Shell.ActivePage!;
            Field<TextBox>(returnForm, "_txtNote").Text = "Rách bìa";
            dialogChoices.Enqueue(DialogResult.No);
            refreshBtn.PerformClick();
            Application.DoEvents();
            Check(Field<TextBox>(returnForm, "_txtNote").Text == "Rách bìa", "Return dirty refresh No preserves note");
            dialogChoices.Enqueue(DialogResult.Yes);
            refreshBtn.PerformClick();
            Pump(() => Field<TextBox>(returnForm, "_txtNote").Text == "" && refreshBtn.Enabled, fixture);
            Check(true, "Return dirty refresh Yes clears form");

            main.Navigate("renew");
            var renewForm = (RenewForm)main.Shell.ActivePage!;
            refreshBtn.PerformClick();
            Pump(() => Field<DataGridView>(renewForm, "grid").Rows.Count == 1 && refreshBtn.Enabled, fixture);
            Field<CheckBox>(renewForm, "confirmed").Checked = true;
            dialogChoices.Enqueue(DialogResult.No);
            int renewBefore = requests.Count(r => r.Command == "TV3_RENEW_LIST");
            refreshBtn.PerformClick();
            Application.DoEvents();
            Check(Field<CheckBox>(renewForm, "confirmed").Checked && requests.Count(r => r.Command == "TV3_RENEW_LIST") == renewBefore,
                "Renew dirty refresh No keeps confirmation check");
            dialogChoices.Enqueue(DialogResult.Yes);
            refreshBtn.PerformClick();
            Pump(() => requests.Count(r => r.Command == "TV3_RENEW_LIST") == renewBefore + 1 && refreshBtn.Enabled, fixture);
            Check(!Field<CheckBox>(renewForm, "confirmed").Checked, "Renew dirty refresh Yes reloads rows");

            main.Navigate("violations");
            var violForm = (ViolationCalcForm)main.Shell.ActivePage!;
            var violGrid = Field<DataGridView>(violForm, "grid");
            var violNextBtn = UiTheme.Descendants(violForm).OfType<Button>().Single(b => b.Name == "violationNextButton");
            Pump(() => violGrid.Rows.Count == 1 && refreshBtn.Enabled, fixture);
            Check(violGrid.CurrentRow is null && violGrid.SelectedRows.Count == 0 && !violNextBtn.Enabled && violForm.UiStep == 1,
                "ViolationCalcForm starts on Step 1 without auto-selecting row 0");
            violGrid.CurrentCell = violGrid.Rows[0].Cells[0];
            Application.DoEvents();
            Check(violNextBtn.Enabled, "selecting a row in ViolationCalcForm enables Lập vi phạm");
            violNextBtn.PerformClick();
            Application.DoEvents();
            Check(violForm.UiStep == 2, "clicking Lập vi phạm advances ViolationCalcForm to Step 2");
            Field<TextBox>(violForm, "basis").Text = "Ghi chú mới";
            dialogChoices.Enqueue(DialogResult.No);
            int violBefore = requests.Count(r => r.Command == "TV3_VIOLATION_CANDIDATES");
            refreshBtn.PerformClick();
            Application.DoEvents();
            Check(violForm.UiStep == 2 && Field<TextBox>(violForm, "basis").Text == "Ghi chú mới" && requests.Count(r => r.Command == "TV3_VIOLATION_CANDIDATES") == violBefore,
                "ViolationCalc dirty refresh No preserves basis text and Step 2");
            dialogChoices.Enqueue(DialogResult.Yes);
            refreshBtn.PerformClick();
            Pump(() => requests.Count(r => r.Command == "TV3_VIOLATION_CANDIDATES") == violBefore + 1 && refreshBtn.Enabled, fixture);
            Check(violForm.UiStep == 1 && violGrid.CurrentRow is null && violGrid.SelectedRows.Count == 0,
                "ViolationCalc dirty refresh Yes returns to Step 1 and reloads candidates with no auto-selection");

            main.Navigate("collection");
            var fineForm = (FineReceiptForm)main.Shell.ActivePage!;
            var fineGrid = Field<DataGridView>(fineForm, "_grid");
            Pump(() => fineGrid.Rows.Count == 2, fixture);
            Check(fineGrid.Rows[1].Cells["Status"].Value?.ToString() == "Đã xử lý (PT #55)" && fineGrid.Rows[1].Cells["Selected"].ReadOnly,
                "FineReceiptForm retains processed DA_XU_LY violations with clear status and blocks selecting them");
            fineGrid.Rows[0].Cells["Selected"].Value = true;
            dialogChoices.Enqueue(DialogResult.No);
            int fineBefore = requests.Count(r => r.Command == "TV3_UNPAID");
            refreshBtn.PerformClick();
            Application.DoEvents();
            Check(Convert.ToBoolean(fineGrid.Rows[0].Cells["Selected"].Value)
                && requests.Count(r => r.Command == "TV3_UNPAID") == fineBefore,
                "FineReceipt dirty refresh No keeps selected checkboxes");
            dialogChoices.Enqueue(DialogResult.Yes);
            refreshBtn.PerformClick();
            Pump(() => requests.Count(r => r.Command == "TV3_UNPAID") == fineBefore + 1 && refreshBtn.Enabled, fixture);
            Check(!Convert.ToBoolean(fineGrid.Rows[0].Cells["Selected"].Value),
                "FineReceipt dirty refresh Yes reloads items");

            main.ShowLogin(baseSession with { Role = "QUAN_LY_THU_VIEN" });
            main.Navigate("void-violation");
            var mgrVoidForm = (ThuVienDAU.Circulation.VP03.VoidViolationForm)main.Shell.ActivePage!;
            var mgrVoidGrid = Field<DataGridView>(mgrVoidForm, "_grid");
            Pump(() => mgrVoidGrid.Rows.Count == 2 && refreshBtn.Enabled, fixture);
            Check(mgrVoidGrid.Rows[0].Cells["Status"].Value?.ToString() == "Chưa xử lý"
                && mgrVoidGrid.Rows[1].Cells["Status"].Value?.ToString() == "Đã xử lý (PT #55)",
                "QUAN_LY_THU_VIEN sees and searches both unpaid and processed violations with clear statuses");

            // 6. ReaderDirectoryForm copy tests (real clipboard, backed up & restored in finally)
            main.ShowLogin(baseSession with { Role = "QUAN_LY_THU_VIEN" });
            main.Navigate("readers");
            var dir = (ReaderDirectoryForm)main.Shell.ActivePage!;
            var dirGrid = Field<DataGridView>(dir, "grid");
            Pump(() => dirGrid.Rows.Count == 2 && refreshBtn.Enabled, fixture);

            // 6a. Empty grid edge cases (search returning 0 rows)
            Field<TextBox>(dir, "searchBox").Text = "khong-ton-tai";
            refreshBtn.PerformClick();
            Pump(() => dirGrid.Rows.Count == 0 && refreshBtn.Enabled, fixture);
            Check(dirGrid.Rows.Count == 0, "reader grid handles zero-result search");
            Check(IsMenuCancelledOnOpen(dirGrid), "context menu cancels on empty reader grid");
            SendGridKey(dirGrid, Keys.Control | Keys.C);
            SendGridKey(dirGrid, Keys.Control | Keys.Shift | Keys.C);

            // Load 2 synthetic rows
            Field<TextBox>(dir, "searchBox").Text = "00";
            refreshBtn.PerformClick();
            Pump(() => dirGrid.Rows.Count == 2 && refreshBtn.Enabled, fixture);

            // Hide ReaderId and adjust DisplayIndex to verify visible-only + DisplayIndex ordering
            dirGrid.Columns["ReaderId"]!.Visible = false;
            dirGrid.Columns["Name"]!.DisplayIndex = 0;
            dirGrid.Columns["SchoolId"]!.DisplayIndex = 1;

            // 6b. Double click cell with leading zero
            int schoolCol = dirGrid.Columns["SchoolId"]!.Index;
            int nameCol = dirGrid.Columns["Name"]!.Index;
            dirGrid.CurrentCell = dirGrid.Rows[0].Cells[schoolCol];
            typeof(DataGridView).GetMethod("OnCellDoubleClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(dirGrid, new object[] { new DataGridViewCellEventArgs(schoolCol, 0) });
            Check(Clipboard.GetText() == "00235122", "double click preserves leading zero SchoolId on clipboard");

            // 6c. Ctrl+C copies Vietnamese Unicode Name cell
            dirGrid.CurrentCell = dirGrid.Rows[0].Cells[nameCol];
            SendGridKey(dirGrid, Keys.Control | Keys.C);
            Check(Clipboard.GetText() == "Nguyễn Văn Ánh — ĐÀ NẴNG", "Ctrl+C copies Vietnamese Unicode cell text");

            // 6d. Right-click row 1 moves CurrentRow from 0 to 1 and copies row 1 via ContextMenuStrip
            var row1CellRect = dirGrid.GetCellDisplayRectangle(nameCol, 1, false);
            RightMouseDown(dirGrid, row1CellRect.X + 4, row1CellRect.Y + 4);
            Check(!IsMenuCancelledOnOpen(dirGrid) && dirGrid.CurrentRow?.Index == 1, "right click on row 1 selects row 1 and allows menu");
            ClickMenuItem(dirGrid.ContextMenuStrip!, "Sao chép mã trường");
            Check(Clipboard.GetText() == "00998877", "right click -> Sao chép mã trường copies row 1 leading-zero SchoolId");
            ClickMenuItem(dirGrid.ContextMenuStrip!, "Sao chép họ tên");
            Check(Clipboard.GetText() == "Trần Thị Minh Thư", "right click -> Sao chép họ tên copies row 1 name");
            ClickMenuItem(dirGrid.ContextMenuStrip!, "Sao chép ô");
            Check(Clipboard.GetText() == "Trần Thị Minh Thư", "right click -> Sao chép ô copies clicked cell");

            // 6e. Full row copy (DisplayIndex order + visible columns only)
            SendGridKey(dirGrid, Keys.Control | Keys.Shift | Keys.C);
            var fullRowText = Clipboard.GetText();
            var lines = fullRowText.Split(Environment.NewLine);
            Check(!lines.Any(l => l.StartsWith(dirGrid.Columns["ReaderId"]!.HeaderText + ":"))
                && lines[0].EndsWith("Trần Thị Minh Thư")
                && lines[1].EndsWith("00998877"),
                "Ctrl+Shift+C copies visible columns in DisplayIndex order and excludes hidden column");

            // 6f. Empty cell value does not overwrite clipboard or crash
            int majorCol = dirGrid.Columns["Major"]!.Index;
            dirGrid.CurrentCell = dirGrid.Rows[1].Cells[majorCol]; // empty string ""
            typeof(DataGridView).GetMethod("OnCellDoubleClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(dirGrid, new object[] { new DataGridViewCellEventArgs(majorCol, 1) });
            Check(Clipboard.GetText() == fullRowText, "double-clicking empty string cell leaves clipboard intact without error");

            // 6g. Right-click header row cancels menu and does not copy stale row
            var headerRect = dirGrid.GetCellDisplayRectangle(nameCol, -1, false);
            RightMouseDown(dirGrid, headerRect.X + 5, headerRect.Y + 5);
            Check(IsMenuCancelledOnOpen(dirGrid), "right click on column header clears selection and cancels menu");

            // 6h. Right-click empty whitespace below rows cancels menu and does not copy stale row
            dirGrid.CurrentCell = dirGrid.Rows[0].Cells[nameCol];
            int belowRowsY = dirGrid.ColumnHeadersHeight + dirGrid.Rows.Cast<DataGridViewRow>().Sum(r => r.Height) + 25;
            Require(belowRowsY < dirGrid.ClientSize.Height, "reader grid must have whitespace below 2 rows for hit test");
            RightMouseDown(dirGrid, 20, belowRowsY);
            Check(IsMenuCancelledOnOpen(dirGrid), "right click on whitespace below rows clears selection and cancels menu");

            // 6i. Clipboard busy (ExternalException) shows warning dialog cleanly
            dirGrid.CurrentCell = dirGrid.Rows[0].Cells[schoolCol];
            using (var lockForm = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) })
            {
                lockForm.Show();
                Require(OpenClipboard(lockForm.Handle), "Win32 OpenClipboard must acquire lock for ExternalException test");
                try
                {
                    int beforeWarn = dialogTitles.Count;
                    SendGridKey(dirGrid, Keys.Control | Keys.C);
                    Pump(() => dialogTitles.Count > beforeWarn, fixture);
                    Check(dialogTitles.Last() == "Sao chép", "ExternalException while clipboard is locked shows Sao chép warning dialog");
                }
                finally
                {
                    CloseClipboard();
                }
            }

            Program.Capture(main.Shell, Path.Combine(output, "readers-with-rows.png"));

            // 7. Pagination (max 5 rows/page, ID order, no vertical grid scrollbar, icon First/Prev/Next/Last buttons, removed footer/sidebar hint bars) & redesigned HomePage
            Field<TextBox>(dir, "searchBox").Text = "tam-nhap";
            var previousDir = dir;
            main.Navigate("home");
            Application.DoEvents();
            var homePage = main.Shell.ActivePage!;
            var homeTexts = UiTheme.Descendants(homePage).Select(c => c.Text).ToArray();
            Check(!homeTexts.Any(t => t.Contains("Chào bạn") || t.Contains("MỘT NGÀY") || t.Contains("Việc cần chú ý") || t.Contains("Lịch phục vụ") || t.Contains("Hướng dẫn sử dụng") || t.Contains("Danh mục chức năng"))
                && homeTexts.Contains("Thông tin phiên làm việc")
                && homeTexts.Contains("Tác vụ trọng tâm"),
                "HomePage keeps session info and quick tasks without Danh mục chức năng or conversational filler");
            var openButtons = UiTheme.Descendants(homePage).OfType<Button>().Where(b => b.Text == "Mở chức năng").ToArray();
            Check(openButtons.Length == 3, $"HomePage exposes 3 primary action buttons for staff role (got {openButtons.Length})");
            openButtons[0].PerformClick();
            Application.DoEvents();
            Check(main.Shell.CurrentRoute == "import", "HomePage primary action opens target module route");
            main.Navigate("readers");
            dir = (ReaderDirectoryForm)main.Shell.ActivePage!;
            dirGrid = Field<DataGridView>(dir, "grid");
            Pump(() => dirGrid.Rows.Count == 2 && refreshBtn.Enabled, fixture);
            Check(!ReferenceEquals(dir, previousDir) && Field<TextBox>(dir, "searchBox").Text == "",
                "navigating away and returning recreates a clean fresh workspace page");
            static bool IsVisibleInShell(Control control, Control root)
            {
                for (Control? c = control; c is not null; c = c.Parent)
                {
                    if (!c.Visible) return false;
                    if (ReferenceEquals(c, root)) return true;
                }
                return false;
            }
            var visibleShellTexts = UiTheme.Descendants(main.Shell)
                .Where(c => IsVisibleInShell(c, main.Shell))
                .Select(c => c.Text)
                .ToArray();
            Check(!visibleShellTexts.Any(t => t.Contains("Hướng dẫn sử dụng") || t.Contains("Dùng thẻ trường để định danh") || t.Contains("Nháy đúp ô để sao chép") || t.Contains("Đã yêu cầu tải lại"))
                && UiTheme.Descendants(dir).All(c => c.Name != "PageFooter"),
                "sidebar help block, shell status bar, and PageFooter hint text are removed from visible UI");
            dirGrid.Columns["ReaderId"]!.Visible = true;
            dirGrid.Columns["ReaderId"]!.DisplayIndex = 0;
            Field<TextBox>(dir, "searchBox").Text = "43-doc-gia";
            refreshBtn.PerformClick();
            Pump(() => dirGrid.Rows.Count == 5 && refreshBtn.Enabled, fixture);
            var readerPager = UiGridPager.For(dirGrid)!;
            var rFirst = UiTheme.Descendants(readerPager).OfType<Button>().Single(b => b.Name == "PagerFirstButton");
            var rPrev = UiTheme.Descendants(readerPager).OfType<Button>().Single(b => b.Name == "PagerPrevButton");
            var rNext = UiTheme.Descendants(readerPager).OfType<Button>().Single(b => b.Name == "PagerNextButton");
            var rLast = UiTheme.Descendants(readerPager).OfType<Button>().Single(b => b.Name == "PagerLastButton");
            var rInfo = UiTheme.Descendants(readerPager).OfType<Label>().Single(l => l.Name == "PagerInfoLabel");
            Check(dirGrid.ScrollBars == ScrollBars.Horizontal
                && !rFirst.Enabled && !rPrev.Enabled && rNext.Enabled && rLast.Enabled
                && rFirst.Image is not null && rPrev.Image is not null && rNext.Image is not null && rLast.Image is not null
                && rInfo.Text == "Trang 1 / 9 · 43 dòng"
                && Convert.ToInt32(dirGrid.Rows[0].Cells["ReaderId"].Value) == 1
                && Convert.ToInt32(dirGrid.Rows[4].Cells["ReaderId"].Value) == 5,
                "readers pager displays max 5 rows ordered by ID with icon controls and no vertical scrollbar");

            var pagedShotPath = Path.Combine(output, "readers-paged-5.png");
            Program.Capture(main.Shell, pagedShotPath);
            using (var pagedBmp = new Bitmap(pagedShotPath))
            {
                var nextTopLeft = main.Shell.PointToClient(rNext.PointToScreen(Point.Empty));
                int inkPixels = 0;
                for (int y = nextTopLeft.Y + 4; y < nextTopLeft.Y + rNext.Height - 4; y++)
                    for (int x = nextTopLeft.X + 4; x < nextTopLeft.X + rNext.Width - 4; x++)
                    {
                        var px = pagedBmp.GetPixel(x, y);
                        if (px.R < 90 && px.G < 90 && px.B < 90) inkPixels++;
                    }
                Check(inkPixels >= 10, $"pager Next icon button paints visible icon pixels ({inkPixels} px)");
            }

            rNext.PerformClick();
            Application.DoEvents();
            Check(dirGrid.Rows.Count == 5 && rInfo.Text == "Trang 2 / 9 · 43 dòng"
                && Convert.ToInt32(dirGrid.Rows[0].Cells["ReaderId"].Value) == 6
                && Convert.ToInt32(dirGrid.Rows[4].Cells["ReaderId"].Value) == 10
                && rFirst.Enabled && rPrev.Enabled && rNext.Enabled && rLast.Enabled,
                "readers Next icon advances to rows 6-10");

            rLast.PerformClick();
            Application.DoEvents();
            Check(dirGrid.Rows.Count == 3 && rInfo.Text == "Trang 9 / 9 · 43 dòng"
                && Convert.ToInt32(dirGrid.Rows[0].Cells["ReaderId"].Value) == 41
                && Convert.ToInt32(dirGrid.Rows[2].Cells["ReaderId"].Value) == 43
                && rFirst.Enabled && rPrev.Enabled && !rNext.Enabled && !rLast.Enabled,
                "readers Last icon jumps to final page rows 41-43");

            rPrev.PerformClick();
            Application.DoEvents();
            Check(dirGrid.Rows.Count == 5 && rInfo.Text == "Trang 8 / 9 · 43 dòng"
                && Convert.ToInt32(dirGrid.Rows[0].Cells["ReaderId"].Value) == 36,
                "readers Prev icon returns to page 8");

            rFirst.PerformClick();
            Application.DoEvents();
            Check(dirGrid.Rows.Count == 5 && rInfo.Text == "Trang 1 / 9 · 43 dòng"
                && Convert.ToInt32(dirGrid.Rows[0].Cells["ReaderId"].Value) == 1,
                "readers First icon returns to page 1");
            int nameInitialWidth = dirGrid.Columns["Name"]!.Width;
            dirGrid.Columns["Name"]!.Width = nameInitialWidth + 55;
            rNext.PerformClick();
            Application.DoEvents();
            Check(dirGrid.AllowUserToResizeColumns
                && dirGrid.AutoSizeColumnsMode == DataGridViewAutoSizeColumnsMode.None
                && dirGrid.Columns["Name"]!.Resizable == DataGridViewTriState.True
                && dirGrid.Columns["Name"]!.Width == nameInitialWidth + 55,
                "reader grid allows user column dragging and preserves resized width across pages");

            main.Navigate("import");
            Application.DoEvents();
            var importPageTexts = UiTheme.Descendants(main.Shell.ActivePage!).Select(c => c.Text).ToArray();
            Check(!importPageTexts.Any(t => t.Contains("Định dạng Excel/CSV") || t.Contains("Tài khoản sinh viên:")),
                "ReaderImportForm removes bottom note blocks");

            main.Navigate("stock-report");
            Application.DoEvents();
            var stockRep = (StockReportForm)main.Shell.ActivePage!;
            Check(Equals(Field<TextBox>(stockRep, "ddc").Tag, "ui-dropdown"),
                "StockReportForm converts DDC filter to option dropdown");

            main.ShowLogin(baseSession with { Role = "QUAN_LY_THU_VIEN" });
            main.Navigate("reader-report");
            Application.DoEvents();
            var readerRep = (ReaderReportForm)main.Shell.ActivePage!;
            Check(Equals(Field<TextBox>(readerRep, "facultyBox").Tag, "ui-dropdown")
                && Equals(Field<TextBox>(readerRep, "majorBox").Tag, "ui-dropdown"),
                "ReaderReportForm converts Faculty and Major filters to option dropdowns");

            return45Titles = true;
            returnManyDdc = true;
            main.ShowLogin(baseSession with { Role = "BIEN_MUC" });
            main.Navigate("titles");
            var titleForm = (TitleForm)main.Shell.ActivePage!;
            var titleGrid = Field<DataGridView>(titleForm, "Grid");
            Pump(() => titleGrid.Rows.Count == 5 && !titleForm.UseWaitCursor, fixture);
            var titlePager = UiGridPager.For(titleGrid)!;
            var tInfo = UiTheme.Descendants(titlePager).OfType<Label>().Single(l => l.Name == "PagerInfoLabel");
            var tLast = UiTheme.Descendants(titlePager).OfType<Button>().Single(b => b.Name == "PagerLastButton");
            var tFirst = UiTheme.Descendants(titlePager).OfType<Button>().Single(b => b.Name == "PagerFirstButton");
            Check(titleGrid.ScrollBars == ScrollBars.Horizontal && tInfo.Text == "Trang 1 / 9 · 43 dòng"
                && Convert.ToInt32(titleGrid.Rows[0].Cells["IdDauTaiLieu"].Value) == 1
                && Convert.ToInt32(titleGrid.Rows[4].Cells["IdDauTaiLieu"].Value) == 5,
                "titles screen auto-loads max 5 rows/page ordered by IdDauTaiLieu");
            Program.Capture(main.Shell, Path.Combine(output, "titles-paged-5.png"));
            tLast.PerformClick();
            Application.DoEvents();
            Check(titleGrid.Rows.Count == 3 && tInfo.Text == "Trang 9 / 9 · 43 dòng"
                && Convert.ToInt32(titleGrid.Rows[0].Cells["IdDauTaiLieu"].Value) == 41,
                "titles Last icon jumps to final page");
            tFirst.PerformClick();
            Application.DoEvents();
            Check(titleGrid.Rows.Count == 5 && tInfo.Text == "Trang 1 / 9 · 43 dòng",
                "titles First icon returns to page 1");

            // TitleForm Add dialog DDC & ViTriTraDDC option dropdowns
            bool titleEditorVerified = false;
            customModalHandler = modal =>
            {
                var dropdownBoxes = UiTheme.Descendants(modal).OfType<TextBox>().Where(t => Equals(t.Tag, "ui-dropdown")).ToArray();
                var ddcBox = dropdownBoxes[0];
                var posBox = dropdownBoxes[1];
                var statusCombo = UiTheme.Descendants(modal).OfType<ComboBox>().First(c => c.Items.Contains("CHUA_PHAN_LOAI"));
                Check(dropdownBoxes.Length == 2 && ddcBox.Enabled && posBox.Enabled && statusCombo.SelectedItem?.ToString() == "CHUA_PHAN_LOAI",
                    "TitleForm keeps DDC and ViTriTraDDC clickable when CHUA_PHAN_LOAI");
                modal.Location = new Point(40, 40);
                Application.DoEvents();
                Program.Capture(modal, Path.Combine(output, "title-editor.png"));
                typeof(Control).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(ddcBox, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 8, 8, 0) });
                var ddcPopup = UiSearchDropdown.For(ddcBox)!;
                Pump(() => ddcPopup.IsOpen && ddcPopup.CurrentOptions.Length > 8, fixture);
                int beforeTop = ddcPopup.OptionList.TopIndex;
                typeof(Control).GetMethod("OnMouseWheel", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(ddcBox, new object[] { new MouseEventArgs(MouseButtons.None, 0, 8, 8, -120) });
                Application.DoEvents();
                int afterTop = ddcPopup.OptionList.TopIndex;
                Check(afterTop > beforeTop,
                    "TitleForm DDC dropdown supports mouse-wheel scrolling across long lists");
                ddcBox.Text = "7";
                Pump(() => ddcPopup.IsOpen && ddcPopup.CurrentOptions.All(o => o.Value.Contains('7') || o.Label.Contains('7')), fixture);
                var codesStartingWith7 = ddcPopup.CurrentOptions.Select(o => o.Value).ToArray();
                Check(codesStartingWith7.Contains("740") && codesStartingWith7.Contains("627") && !codesStartingWith7.Contains("005")
                    && statusCombo.SelectedItem?.ToString() == "DU_KIEN",
                    "TitleForm DDC dropdown filters live on '7' and switches CHUA_PHAN_LOAI to DU_KIEN");
                int idx740 = Array.FindIndex(ddcPopup.CurrentOptions, o => o.Value == "740");
                var rect740 = ddcPopup.OptionList.GetItemRectangle(idx740);
                typeof(Control).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(ddcPopup.OptionList, new object[] { new MouseEventArgs(MouseButtons.Left, 1, rect740.X + 10, rect740.Y + 10, 0) });
                Application.DoEvents();
                Check(!ddcPopup.IsOpen && ddcBox.Text == "740" && posBox.Text == "DDC23 · 740 · Thiết kế, nghệ thuật",
                    "TitleForm clicking item '740' in filtered list commits '740' and auto-fills ViTriTraDDC");
                statusCombo.SelectedItem = "CHUA_PHAN_LOAI";
                Application.DoEvents();
                Check(ddcBox.Enabled && posBox.Enabled && ddcBox.Text == "" && posBox.Text == "",
                    "TitleForm switching back to CHUA_PHAN_LOAI clears DDC fields while remaining clickable");
                titleEditorVerified = ddcBox.Enabled && posBox.Enabled && ddcBox.Text == "";
                modal.DialogResult = DialogResult.Cancel;
            };
            var addTitleBtn = UiTheme.Descendants(titleForm).OfType<Button>().Single(b => b.Text == "Thêm đầu tài liệu");
            addTitleBtn.PerformClick();
            Pump(() => titleEditorVerified, fixture);
            customModalHandler = null;
            return45Titles = false;
            returnManyDdc = false;

            main.Navigate("copies");
            var copyForm = (CopyForm)main.Shell.ActivePage!;
            Pump(() => refreshBtn.Enabled, fixture);
            bool copyEditorVerified = false;
            customModalHandler = modal =>
            {
                var fieldTitles = UiTheme.Descendants(modal).OfType<Label>().Select(l => l.Text).ToArray();
                var priceBox = UiTheme.Descendants(modal).OfType<UiField>()
                    .Single(f => UiTheme.Descendants(f).OfType<Label>().Any(l => l.Text.StartsWith("Giá bìa", StringComparison.Ordinal)))
                    .Controls.OfType<Panel>().Single().Controls.OfType<TextBox>().Single();
                priceBox.Text = "4000";
                priceBox.SelectionStart = priceBox.Text.Length;
                string after4000 = priceBox.Text;
                priceBox.Text = "1200000";
                string after1200000 = priceBox.Text;
                var cancelBtn = modal.CancelButton as Button;
                Check(!fieldTitles.Contains("Số đăng ký cá biệt") && !fieldTitles.Contains("Barcode")
                    && cancelBtn is not null && cancelBtn.Text == "Hủy" && cancelBtn.DialogResult == DialogResult.Cancel
                    && after4000 == "4.000" && after1200000 == "1.200.000",
                    "CopyForm omits DKCB/Barcode inputs, uses Hủy cancel button, and auto-formats GiaBia with thousand dots");
                copyEditorVerified = true;
                modal.DialogResult = DialogResult.Cancel;
            };
            UiTheme.Descendants(copyForm).OfType<Button>().Single(b => b.Text == "Thêm bản sách").PerformClick();
            Pump(() => copyEditorVerified, fixture);
            customModalHandler = null;

            main.Navigate("reader-accounts");
            var accountForm = (ReaderAccountForm)main.Shell.ActivePage!;
            var accountGrid = Field<DataGridView>(accountForm, "grid");
            Pump(() => accountGrid.Columns.Contains("AccountId") && refreshBtn.Enabled, fixture);
            var visibleAccountHeaders = accountGrid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).Select(c => c.HeaderText).ToArray();
            Check(!accountGrid.Columns["ReaderId"]!.Visible && !accountGrid.Columns["ReaderCode"]!.Visible
                && visibleAccountHeaders.Length == visibleAccountHeaders.Distinct().Count(),
                "ReaderAccountForm hides duplicate ReaderId/ReaderCode columns and keeps unique headers");

            // 8. ReaderDirectoryForm right-click -> Khóa / mở quyền mượn popup dialog (hidden for QUAN_LY_THU_VIEN, available only for THU_THU)
            main.ShowLogin(baseSession with { Role = "QUAN_LY_THU_VIEN" });
            main.Navigate("readers");
            dir = (ReaderDirectoryForm)main.Shell.ActivePage!;
            dirGrid = Field<DataGridView>(dir, "grid");
            Pump(() => dirGrid.Rows.Count == 2 && refreshBtn.Enabled, fixture);
            Check(!UiTheme.Descendants(dir).OfType<Button>().Any(b => b.Name is "blockButton" or "unblockButton")
                && !UiTheme.Descendants(dir).OfType<Label>().Any(l => l.Text == "Quyền mượn")
                && !UiTheme.Descendants(dir).OfType<Label>().Any(l => l.Text.Contains("Hồ sơ cập nhật từ danh sách trường")),
                "ReaderDirectoryForm removes bottom Quyền mượn card and bottom note");
            RightMouseDown(dirGrid, dirGrid.GetCellDisplayRectangle(1, 0, false).X + 4, dirGrid.GetCellDisplayRectangle(1, 0, false).Y + 4);
            Check(!IsMenuCancelledOnOpen(dirGrid)
                && !dirGrid.ContextMenuStrip!.Items.OfType<ToolStripItem>().Single(i => i.Text == "Khóa / mở quyền mượn").Available,
                "context menu hides 'Khóa / mở quyền mượn' for library manager role");

            main.ShowLogin(baseSession with { Role = "THU_THU" });
            main.Navigate("readers");
            var deskReaders = (ReaderDirectoryForm)main.Shell.ActivePage!;
            var deskGrid = Field<DataGridView>(deskReaders, "grid");
            Pump(() => deskGrid.Rows.Count == 2 && refreshBtn.Enabled, fixture);
            RightMouseDown(deskGrid, deskGrid.GetCellDisplayRectangle(1, 0, false).X + 4, deskGrid.GetCellDisplayRectangle(1, 0, false).Y + 4);
            var permMenuItem = deskGrid.ContextMenuStrip!.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "Khóa / mở quyền mượn");
            Check(!IsMenuCancelledOnOpen(deskGrid) && permMenuItem.Available,
                "context menu exposes 'Khóa / mở quyền mượn' for librarian role");

            allowReaderEditCommand = true;
            bool dialogVerified = false;
            customModalHandler = modal =>
            {
                var nameInput = Field<TextBox>(modal, "nameBox");
                var typeCombo = Field<ComboBox>(modal, "typeBox");
                var borrowCombo = Field<ComboBox>(modal, "borrowBox");
                var suspendTimedCheck = Field<CheckBox>(modal, "suspendTimedCheckBox");
                var suspensionDaysInput = Field<NumericUpDown>(modal, "suspensionDaysBox");
                var reasonInput = Field<TextBox>(modal, "reasonBox");
                var cancelBtn = Field<Button>(modal, "cancelButton");
                var confirmBtn = Field<Button>(modal, "confirmButton");
                modal.Location = new Point(40, 40);
                Application.DoEvents();
                Check(!suspendTimedCheck.Enabled && !suspensionDaysInput.Enabled,
                    "ReaderEditDialog disables suspension days until borrowing is locked");
                int beforeWheelIndex = borrowCombo.SelectedIndex;
                int beforeTypeIndex = typeCombo.SelectedIndex;
                typeof(Control).GetMethod("OnMouseWheel", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(borrowCombo, new object[] { new HandledMouseEventArgs(MouseButtons.None, 0, 10, 10, -120) });
                typeof(Control).GetMethod("OnMouseWheel", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(typeCombo, new object[] { new HandledMouseEventArgs(MouseButtons.None, 0, 10, 10, -120) });
                Check(borrowCombo.SelectedIndex == beforeWheelIndex && typeCombo.SelectedIndex == beforeTypeIndex,
                    "ComboBox ignores accidental MouseWheel when dropdown is closed");
                Program.Capture(modal, Path.Combine(output, "reader-edit-dialog.png"));
                Check(confirmBtn.BackColor == UiTheme.Primary && cancelBtn.BackColor == Color.White
                    && confirmBtn.Text == "Xác nhận" && cancelBtn.Text == "Hủy",
                    "ReaderEditDialog shows red confirm button and white cancel button");
                nameInput.Text = "Nguyễn Văn Ánh (Đã sửa)";
                borrowCombo.SelectedIndex = 1; // Khóa quyền mượn
                suspendTimedCheck.Checked = true;
                suspensionDaysInput.Value = 14;
                reasonInput.Text = "Khóa tạm thời để xác minh hồ sơ";
                dialogVerified = true;
                confirmBtn.PerformClick();
            };
            int updateBefore = requests.Count(r => r.Command == "TV1_READER_UPDATE");
            int searchBeforeUpdate = requests.Count(r => r.Command == "TV1_READER_SEARCH");
            permMenuItem.PerformClick();
            Pump(() => dialogVerified && requests.Count(r => r.Command == "TV1_READER_UPDATE") == updateBefore + 1
                && requests.Count(r => r.Command == "TV1_READER_SEARCH") >= searchBeforeUpdate + 1, fixture);
            customModalHandler = null;
            allowReaderEditCommand = false;
            var updatePayload = requests.Last(r => r.Command == "TV1_READER_UPDATE").Payload!.Value;
            Check(updatePayload.GetProperty("name").GetString() == "Nguyễn Văn Ánh (Đã sửa)"
                && !updatePayload.GetProperty("canBorrow").GetBoolean()
                && updatePayload.GetProperty("suspensionDays").GetInt32() == 14
                && updatePayload.GetProperty("reason").GetString() == "Khóa tạm thời để xác minh hồ sơ",
                "ReaderEditDialog submits basic info, suspensionDays, and borrow permission update over TV1_READER_UPDATE");

            // 9. StocktakeForm -> 4-step workflow enforces sequence + interactive Vị trí thực tế dropdown
            main.ShowLogin(baseSession with { Role = "BIEN_MUC" });
            main.Navigate("inventory");
            var stocktakeForm = (ThuVienDAU.Catalog.StocktakeForm)main.Shell.ActivePage!;
            var roundsGrid = Field<DataGridView>(stocktakeForm, "rounds");
            Pump(() => refreshBtn.Enabled && roundsGrid.Rows.Count == 2, fixture);
            var actualLocBox = Field<TextBox>(stocktakeForm, "actualLocationBox");
            var stockNextBtn = UiTheme.Descendants(stocktakeForm).OfType<Button>().Single(b => b.Name == "stocktakeNextButton");
            var stockBackBtn = UiTheme.Descendants(stocktakeForm).OfType<Button>().Single(b => b.Name == "stocktakeBackButton");
            var beginBtn = UiTheme.Descendants(stocktakeForm).OfType<Button>().Single(b => b.Text == "Bắt đầu kiểm");
            var closeBtn = UiTheme.Descendants(stocktakeForm).OfType<Button>().Single(b => b.Text == "Chốt đợt kiểm kê");
            var exportBtn = UiTheme.Descendants(stocktakeForm).OfType<Button>().Single(b => b.Text == "Xuất kết quả CSV");

            Check(stocktakeForm.UiStep == 1 && !actualLocBox.Visible && !beginBtn.Visible && !closeBtn.Visible,
                "StocktakeForm starts on Step 1 and hides Step 2/3/4 controls");

            roundsGrid.CurrentCell = roundsGrid.Rows[0].Cells[0]; // DU_KIEN round
            stockNextBtn.PerformClick();
            Pump(() => stocktakeForm.UiStep == 2 && refreshBtn.Enabled, fixture);
            Check(stocktakeForm.UiStep == 2 && beginBtn.Visible && !actualLocBox.Visible && !closeBtn.Visible,
                "StocktakeForm opens DU_KIEN round in Step 2 (must start before scanning)");

            stockBackBtn.PerformClick();
            Pump(() => stocktakeForm.UiStep == 1, fixture);
            roundsGrid.CurrentCell = roundsGrid.Rows[1].Cells[0]; // DANG_KIEM round
            stockNextBtn.PerformClick();
            Pump(() => stocktakeForm.UiStep == 3 && refreshBtn.Enabled, fixture);
            var actualLocDropdown = UiSearchDropdown.For(actualLocBox);
            Check(stocktakeForm.UiStep == 3 && actualLocBox.Visible && actualLocBox.Enabled
                && Equals(actualLocBox.Tag, "ui-dropdown") && actualLocDropdown is not null && !closeBtn.Visible,
                "StocktakeForm opens DANG_KIEM round in Step 3 with interactive Vị trí thực tế dropdown");
            _ = actualLocDropdown!.OpenAsync("");
            Pump(() => actualLocDropdown.IsOpen && actualLocDropdown.CurrentOptions.Length == 2, fixture);
            actualLocDropdown.CommitOption(actualLocDropdown.CurrentOptions[1]);
            Check(stocktakeForm.UiActualLocation?.IdViTri == 2 && actualLocBox.Text.Contains("B2") && actualLocBox.Text.Contains("3"),
                "StocktakeForm Vị trí thực tế dropdown selects and updates actual location");

            stockNextBtn.PerformClick();
            Pump(() => stocktakeForm.UiStep == 4, fixture);
            Check(stocktakeForm.UiStep == 4 && closeBtn.Visible && exportBtn.Visible && !actualLocBox.Visible,
                "StocktakeForm advances from Step 3 to Step 4 finalize/export view");

            // 10. DataGridView: no auto-select by default + clicking outside/blank space clears selection
            main.ShowLogin(baseSession with { Role = "THU_THU" });
            main.Navigate("readers");
            var selDir = (ReaderDirectoryForm)main.Shell.ActivePage!;
            var selGrid = Field<DataGridView>(selDir, "grid");
            var selSearch = Field<TextBox>(selDir, "searchBox");
            Pump(() => selGrid.Rows.Count == 2 && refreshBtn.Enabled, fixture);
            Check(selGrid.CurrentRow is null && selGrid.SelectedRows.Count == 0,
                "ReaderDirectoryForm grid has no row selected by default on load");
            var selRect = selGrid.GetCellDisplayRectangle(1, 1, false);
            LeftMouseDown(selGrid, selRect.X + 4, selRect.Y + 4);
            selGrid.CurrentCell = selGrid.Rows[1].Cells[1];
            Check(selGrid.CurrentRow?.Index == 1 && selGrid.SelectedRows.Count == 1,
                "clicking a row selects it in DataGridView");
            var outsideMsg = new Message { HWnd = selSearch.Handle, Msg = 0x0201 };
            Application.FilterMessage(ref outsideMsg);
            Check(selGrid.CurrentRow is null && selGrid.SelectedRows.Count == 0,
                "clicking outside DataGridView clears row selection");
            selGrid.CurrentCell = selGrid.Rows[0].Cells[1];
            int selBelowRowsY = selGrid.ColumnHeadersHeight + selGrid.Rows.Cast<DataGridViewRow>().Sum(r => r.Height) + 25;
            LeftMouseDown(selGrid, 20, selBelowRowsY);
            Check(selGrid.CurrentRow is null && selGrid.SelectedRows.Count == 0,
                "clicking blank space inside DataGridView clears row selection");

            // 11. DisposalForm layout + DKCB unification across Borrow/Copy/Disposal/Label forms
            main.ShowLogin(baseSession with { Role = "BIEN_MUC" });
            main.Navigate("disposal");
            var disposalForm = (DisposalForm)main.Shell.ActivePage!;
            var disposalGrid = Field<DataGridView>(disposalForm, "grid");
            var disposalSearchBox = Field<TextBox>(disposalForm, "search");
            Pump(() => disposalGrid.Rows.Count == 1 && refreshBtn.Enabled, fixture);
            var findBtn = UiTheme.Descendants(disposalForm).OfType<Button>().Single(b => b.Text == "Tìm kiếm");
            var proposeBtn = UiTheme.Descendants(disposalForm).OfType<Button>().Single(b => b.Text == "Lập đề nghị thanh lý");
            var loadOldBtn = UiTheme.Descendants(disposalForm).OfType<Button>().FirstOrDefault(b => b.Text == "Tải danh sách");
            var searchFrameScreen = disposalSearchBox.Parent!.RectangleToScreen(disposalSearchBox.Parent!.ClientRectangle);
            var findBtnScreen = findBtn.RectangleToScreen(findBtn.ClientRectangle);
            var proposeBtnScreen = proposeBtn.RectangleToScreen(proposeBtn.ClientRectangle);
            var gridScreen = disposalGrid.RectangleToScreen(disposalGrid.ClientRectangle);
            var disposalHeaders = disposalGrid.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText).ToArray();
            var diag = $"loadOld={loadOldBtn is null}; searchFrame={searchFrameScreen}; find={findBtnScreen}; propose={proposeBtnScreen} (vis={proposeBtn.Visible}); grid={gridScreen}; headers=[{string.Join(", ", disposalHeaders)}]";
            Check(loadOldBtn is null
                && Math.Abs(findBtnScreen.Top - searchFrameScreen.Top) <= 8
                && findBtnScreen.Left >= searchFrameScreen.Right
                && proposeBtn.Visible
                && proposeBtnScreen.Top >= searchFrameScreen.Bottom
                && proposeBtnScreen.Bottom <= gridScreen.Top
                && disposalHeaders.Contains("Số ĐKCB")
                && !disposalHeaders.Any(h => h.Contains("Barcode", StringComparison.OrdinalIgnoreCase) || h.Contains("Mã vạch", StringComparison.OrdinalIgnoreCase)),
                "DisposalForm places Tìm kiếm inline, Lập đề nghị thanh lý below search bar, and shows Số ĐKCB without Barcode/Mã vạch :: " + diag);

            // 12. Pickers and ReceiptPreviewForm expose Cancel / Back buttons wired to CancelButton
            var catalogPickerType = typeof(CopyForm).Assembly.GetType("ThuVienDAU.Catalog.CatalogPicker`1")!.MakeGenericType(typeof(TitleItem));
            using (var titlePicker = (Form)Activator.CreateInstance(catalogPickerType, new object[] { baseSession.SessionId, "TV2_TITLE_LIST", "Chọn đầu tài liệu", new[] { ("NhanDe", "Nhan đề") } })!)
            {
                titlePicker.StartPosition = FormStartPosition.Manual;
                titlePicker.Location = new Point(-20000, -20000);
                titlePicker.Show();
                Application.DoEvents();
                var cancelPicker = UiTheme.Descendants(titlePicker).OfType<Button>().SingleOrDefault(b => b.Text == "Hủy");
                Check(cancelPicker is not null && ReferenceEquals(titlePicker.CancelButton, cancelPicker) && cancelPicker.DialogResult == DialogResult.Cancel,
                    "CatalogPicker exposes Hủy button wired to CancelButton");
                cancelPicker!.PerformClick();
            }

            var readerPickerType = typeof(CopyForm).Assembly.GetType("ThuVienDAU.Presentation.ReaderPicker")!;
            using (var readerPicker = (Form)Activator.CreateInstance(readerPickerType, new object[] { baseSession.SessionId })!)
            {
                readerPicker.StartPosition = FormStartPosition.Manual;
                readerPicker.Location = new Point(-20000, -20000);
                readerPicker.Show();
                Application.DoEvents();
                var cancelPicker = UiTheme.Descendants(readerPicker).OfType<Button>().SingleOrDefault(b => b.Text == "Hủy");
                Check(cancelPicker is not null && ReferenceEquals(readerPicker.CancelButton, cancelPicker) && cancelPicker.DialogResult == DialogResult.Cancel,
                    "ReaderPicker exposes Hủy button wired to CancelButton");
                cancelPicker!.PerformClick();
            }

            var sampleSlip = new ReceiptSlipData(
                "PHIẾU MƯỢN TÀI LIỆU",
                "PM-000055",
                [
                    new("Độc giả:", "Nguyễn Minh An (2351220001)"),
                    new("Ngày mượn:", "13/12/2026 17:30"),
                    new("Thủ thư:", "thuthu"),
                    new("Mục đích mượn:", "Mượn thông thường"),
                    new("Số tài liệu:", "2 bản")
                ],
                [
                    new("STT", 0.07f),
                    new("Nhan đề tài liệu / Tác giả", 0.43f),
                    new("Số ĐKCB / ISBN", 0.22f),
                    new("Hạn trả", 0.14f),
                    new("Trạng thái", 0.14f)
                ],
                [
                    ["1", "Kiến trúc máy tính hiện đại\nTác giả: Andrew S. Tanenbaum", "DKCB-000101\nISBN: 978-0133591620", "23/12/2026", "Đang mượn"],
                    ["2", "Cơ sở dữ liệu phân tán\nTác giả: M. Tamer Özsu", "DKCB-000205\nISBN: 978-3030262525", "23/12/2026", "Đang mượn"]
                ],
                ["Bạn đọc kiểm tra số lượng, tình trạng tài liệu và hạn trả trước khi rời quầy."],
                "NGƯỜI MƯỢN",
                "THỦ THƯ LẬP PHIẾU");
            using (var previewForm = new ThuVienDAU.Circulation.ReceiptPreviewForm(new("Phiếu mượn", new[] { "Dòng 1" }, sampleSlip)))
            {
                previewForm.StartPosition = FormStartPosition.Manual;
                previewForm.Location = new Point(40, 40);
                previewForm.Show();
                Application.DoEvents();
                Program.Capture(previewForm, Path.Combine(output, "receipt-preview.png"));
                var backPreview = UiTheme.Descendants(previewForm).OfType<Button>().SingleOrDefault(b => b.Text == "Quay lại");
                Check(backPreview is not null && ReferenceEquals(previewForm.CancelButton, backPreview) && backPreview.DialogResult == DialogResult.Cancel,
                    "ReceiptPreviewForm exposes Quay lại button wired to CancelButton");
                Check(UiTheme.Descendants(previewForm).OfType<TextBox>().Count() == 0,
                    "ReceiptPreviewForm renders structured paper canvas instead of plain TextBox");
                backPreview!.PerformClick();
            }

            // 13. FeedbackForm visibility per role: QUAN_LY_THU_VIEN view-only list, THU_THU send+list+process, DOC_GIA send+own list
            main.ShowLogin(baseSession with { Role = "QUAN_LY_THU_VIEN" });
            main.Navigate("feedback");
            var mgrFeedback = (FeedbackForm)main.Shell.ActivePage!;
            Pump(() => refreshBtn.Enabled, fixture);
            var mgrCards = UiTheme.Descendants(mgrFeedback).OfType<UiCard>().Select(c => c.Controls.OfType<Label>().First().Text).ToArray();
            var mgrButtons = UiTheme.Descendants(mgrFeedback).OfType<Button>().Where(b => b.Visible).Select(b => b.Text).ToArray();
            Check(mgrCards.SequenceEqual(new[] { "Danh sách phản hồi" })
                && mgrButtons.Contains("Tìm kiếm")
                && !mgrButtons.Contains("Gửi phản hồi")
                && !mgrButtons.Contains("Đánh dấu đã xử lý"),
                "FeedbackForm hides send/process cards for QUAN_LY_THU_VIEN and shows view-only list with Tìm kiếm");

            main.ShowLogin(baseSession with { Role = "THU_THU" });
            main.Navigate("feedback");
            var libFeedback = (FeedbackForm)main.Shell.ActivePage!;
            Pump(() => refreshBtn.Enabled, fixture);
            var libCards = UiTheme.Descendants(libFeedback).OfType<UiCard>().Select(c => c.Controls.OfType<Label>().First().Text).ToArray();
            Check(libCards.Contains("Gửi phản hồi") && libCards.Contains("Danh sách phản hồi") && !libCards.Contains("Xử lý phản hồi"),
                "FeedbackForm keeps send and list cards without process card for THU_THU (read/review only)");

            main.ShowLogin(baseSession with { Role = "DOC_GIA", ReaderId = 1 });
            main.Navigate("feedback");
            var readerFeedback = (FeedbackForm)main.Shell.ActivePage!;
            Pump(() => refreshBtn.Enabled, fixture);
            var readerCards = UiTheme.Descendants(readerFeedback).OfType<UiCard>().Select(c => c.Controls.OfType<Label>().First().Text).ToArray();
            Check(readerCards.SequenceEqual(new[] { "Gửi phản hồi", "Phản hồi của tôi" }),
                "FeedbackForm shows send and own list without process card for DOC_GIA");

            // 14. Remove verbose intro banners + unify search button text + Cài đặt ChangePasswordDialog flow
            foreach (var (checkRole, checkRoute) in new[]
            {
                ("QUAN_LY_THU_VIEN", "feedback"),
                ("QUAN_LY_THU_VIEN", "reader-report"),
                ("QUAN_LY_THU_VIEN", "stock-report"),
                ("BIEN_MUC", "titles")
            })
            {
                main.ShowLogin(baseSession with { Role = checkRole });
                main.Navigate(checkRoute);
                var activePage = main.Shell.ActivePage!;
                Pump(() => refreshBtn.Enabled, fixture);
                var body = UiTheme.Descendants(activePage).OfType<Panel>().First(p => p.Name == "PageBody");
                Check(body.Controls.Count == 1 && body.Controls[0] is not Label,
                    $"page '{checkRoute}' removes top intro banner");
                Check(UiTheme.Descendants(activePage).OfType<Button>().Any(b => b.Visible && b.Text == "Tìm kiếm" || checkRoute is "reader-report" or "stock-report"),
                    $"page '{checkRoute}' uses unified Tìm kiếm label when searchable");
            }

            // 15. Study/research semester borrow (4-5 months) + hidden on normal + locked reader blocks Form 2 & Form 3
            {
                allowStudyBorrowCommand = true;
                main.ShowLogin(baseSession with { Role = "THU_THU" });
                main.Navigate("borrow");
                var studyBorrowForm = (BorrowForm)main.Shell.ActivePage!;
                var purposeBox = UiTheme.Descendants(studyBorrowForm).OfType<ComboBox>().Single(c => c.Name == "_cboPurpose");
                var monthsBox = UiTheme.Descendants(studyBorrowForm).OfType<ComboBox>().Single(c => c.Name == "_cboSemesterMonths");
                var noteBox = UiTheme.Descendants(studyBorrowForm).OfType<TextBox>().Single(t => t.Name == "_txtPurposeNote");
                var readerCodeBox = UiTheme.Descendants(studyBorrowForm).OfType<TextBox>().Single(t => t.Name == "_txtReaderCode");
                var findReaderBtn = UiTheme.Descendants(studyBorrowForm).OfType<Button>().Single(b => b.Name == "_btnFindReader");
                var barcodeBox = UiTheme.Descendants(studyBorrowForm).OfType<TextBox>().Single(t => t.Name == "_txtBarcode");
                var addCopyBtn = UiTheme.Descendants(studyBorrowForm).OfType<Button>().Single(b => b.Name == "_btnAddCopy");
                var submitBorrowBtn = UiTheme.Descendants(studyBorrowForm).OfType<Button>().Single(b => b.Name == "_btnSubmit");
                var copyCard = UiTheme.Descendants(studyBorrowForm).OfType<UiCard>().Single(c => c.Controls.OfType<Label>().First().Text == "Thêm sách vào phiếu");
                var purposeCard = UiTheme.Descendants(studyBorrowForm).OfType<UiCard>().Single(c => c.Controls.OfType<Label>().First().Text == "Mục đích mượn & kiểm tra phiếu");

                // Locked reader blocks both Thêm sách vào phiếu and Mục đích mượn & kiểm tra phiếu
                readerCodeBox.Text = "LOCKED-READER";
                findReaderBtn.PerformClick();
                Pump(() => UiTheme.Descendants(studyBorrowForm).OfType<Label>().Any(l => l.Text.Contains("Đang bị khóa")), fixture);
                Check(!copyCard.Enabled && !purposeCard.Enabled && !barcodeBox.Enabled && !purposeBox.Enabled && !submitBorrowBtn.Enabled,
                    "BorrowForm blocks both copy card and purpose card for locked reader");

                // Eligible reader: standard borrow hides semester months & note fields
                readerCodeBox.Text = "2351220001";
                findReaderBtn.PerformClick();
                Pump(() => copyCard.Enabled && purposeCard.Enabled && barcodeBox.Enabled, fixture);
                var monthsFieldPanel = monthsBox.Parent!.Parent!;
                var noteFieldPanel = noteBox.Parent!.Parent!;
                Check(!monthsFieldPanel.Visible && !noteFieldPanel.Visible && purposeBox.Enabled,
                    "BorrowForm hides semester months and note on default standard borrow");
                purposeBox.SelectedIndex = 1;
                Application.DoEvents();
                var due4Text = $"{DateTime.Today.AddMonths(4):dd/MM/yyyy}";
                Check(monthsFieldPanel.Visible && monthsBox.Enabled && noteFieldPanel.Visible && noteBox.Enabled
                    && UiTheme.Descendants(studyBorrowForm).OfType<Label>().Any(l => l.Text.Contains(due4Text) && l.Text.Contains("4 tháng")),
                    "BorrowForm reveals semester months and displays 4-month due date for study/research");
                monthsBox.SelectedIndex = 1;
                Application.DoEvents();
                var due5Text = $"{DateTime.Today.AddMonths(5):dd/MM/yyyy}";
                Check(UiTheme.Descendants(studyBorrowForm).OfType<Label>().Any(l => l.Text.Contains(due5Text) && l.Text.Contains("5 tháng")),
                    "BorrowForm updates displayed due date to 5 months when 5-month semester duration is selected");
                noteBox.Text = "Nghiên cứu đề tài";
                barcodeBox.Text = "DKCB-0001";
                addCopyBtn.PerformClick();
                Pump(() => submitBorrowBtn.Enabled, fixture);
                submitBorrowBtn.PerformClick();
                Pump(() => requests.Any(r => r.Command == "TV3_RECEIPT") && !barcodeBox.Enabled, fixture);
                var borrowPayload = requests.Last(r => r.Command == "TV3_BORROW").Payload!.Value;
                Check(borrowPayload.GetProperty("purpose").GetString() == "HOC_TAP_NGHIEN_CUU"
                    && borrowPayload.GetProperty("semesterMonths").GetInt32() == 5
                    && borrowPayload.GetProperty("purposeNote").GetString() == "Nghiên cứu đề tài",
                    "BorrowForm sends HOC_TAP_NGHIEN_CUU with 5 months and note over TCP");

                // BorrowIdentity hides redundant "Đủ điều kiện mượn..." green text, and dedicated Reserve page handles slips + match + confirm
                allowStudyReserveCommand = true;
                readerCodeBox.Text = "2351220001";
                findReaderBtn.PerformClick();
                Pump(() => copyCard.Enabled && purposeCard.Enabled && barcodeBox.Enabled, fixture);
                Check(!UiTheme.Descendants(studyBorrowForm).OfType<Label>().Any(l => l.Visible && l.Text.Contains("thêm sách vào phiếu ở bên phải")),
                    "BorrowIdentity hides redundant green hint text for eligible reader");

                // BorrowForm rejects DO_AN copy (reading room only) without adding to cart or switching to ReserveForm
                barcodeBox.Text = "DKCB-DOAN";
                addCopyBtn.PerformClick();
                Pump(() => main.Shell.CurrentRoute == "borrow" && addCopyBtn.Enabled && dialogTitles.LastOrDefault() == "Không thể thêm sách", fixture);
                Check(main.Shell.CurrentRoute == "borrow" && requests.Last(r => r.Command == "TV3_COPY_LOOKUP").Payload!.Value.GetProperty("keyword").GetString() == "DKCB-DOAN",
                    "BorrowForm blocks DO_AN project document from take-home borrowing");

                // Out-of-stock barcode on BorrowForm prompts & navigates to dedicated ReserveForm
                dialogChoices.Enqueue(DialogResult.Yes);
                barcodeBox.Text = "DKCB-OUT";
                addCopyBtn.PerformClick();
                Pump(() => main.Shell.CurrentRoute == "reserve" && main.Shell.ActivePage is ReserveForm, fixture);
                var reserveForm = (ReserveForm)main.Shell.ActivePage!;
                var reserveTabs = UiTheme.Descendants(reserveForm).OfType<TabControl>().Single(t => t.Name == "reserveTabs");
                var resTitlesGrid = UiTheme.Descendants(reserveForm).OfType<DataGridView>().Single(g => g.Name == "_gridTitles");
                var createResBtn = UiTheme.Descendants(reserveForm).OfType<Button>().Single(b => b.Name == "_btnCreateReserve");
                Pump(() => reserveTabs.SelectedIndex == 1 && resTitlesGrid.Rows.Count == 1 && createResBtn.Enabled, fixture);
                Check(reserveTabs.TabPages.Cast<TabPage>().Select(t => t.Text).SequenceEqual(new[] { "Nhận sách đặt trước", "Lập phiếu đặt trước" })
                    && reserveTabs.SelectedIndex == 1 && createResBtn.Enabled,
                    "BorrowForm hands off out-of-stock book to dedicated ReserveForm on Lập phiếu đặt trước tab");

                var receiptBeforeCreate = requests.Count(r => r.Command == "TV3_RECEIPT");
                createResBtn.PerformClick();
                Pump(() => requests.Any(r => r.Command == "TV3_RESERVE_CREATE")
                    && requests.Count(r => r.Command == "TV3_RECEIPT") > receiptBeforeCreate, fixture);
                var reservePayload = requests.Last(r => r.Command == "TV3_RESERVE_CREATE").Payload!.Value;
                var reserveReceiptPayload = requests.Last(r => r.Command == "TV3_RECEIPT").Payload!.Value;
                Check(reservePayload.GetProperty("titleId").GetInt32() == 102
                    && reserveReceiptPayload.GetProperty("kind").GetString() == "RESERVATION",
                    "ReserveForm creates reservation over TV3_RESERVE_CREATE and prints RESERVATION slip");

                // Librarian switches to Nhận sách đặt trước tab -> enters DT-000077 -> confirms & prints LOAN slip
                reserveTabs.SelectedIndex = 0;
                Application.DoEvents();
                var matchBox = UiTheme.Descendants(reserveForm).OfType<TextBox>().Single(t => t.Name == "_txtMatchCode");
                var matchBtn = UiTheme.Descendants(reserveForm).OfType<Button>().Single(b => b.Name == "_btnMatchCode");
                var confirmLoanBtn = UiTheme.Descendants(reserveForm).OfType<Button>().Single(b => b.Name == "_btnConfirmLoan");
                matchBox.Text = "DT-000077";
                matchBtn.PerformClick();
                Pump(() => confirmLoanBtn.Enabled, fixture);
                Program.Capture(reserveForm, Path.Combine(output, "reserve-page.png"));
                var receiptBeforeConfirm = requests.Count(r => r.Command == "TV3_RECEIPT");
                confirmLoanBtn.PerformClick();
                Pump(() => requests.Any(r => r.Command == "TV3_RESERVE_CONFIRM_LOAN")
                    && requests.Count(r => r.Command == "TV3_RECEIPT") > receiptBeforeConfirm, fixture);
                var confirmPayload = requests.Last(r => r.Command == "TV3_RESERVE_CONFIRM_LOAN").Payload!.Value;
                var loanReceiptPayload = requests.Last(r => r.Command == "TV3_RECEIPT").Payload!.Value;
                Check(confirmPayload.GetProperty("reservationId").GetInt64() == 77
                    && loanReceiptPayload.GetProperty("kind").GetString() == "LOAN",
                    "ReserveForm matches code DT-000077, confirms loan over TV3_RESERVE_CONFIRM_LOAN, and prints LOAN slip");

                // Librarian selects candidate row -> clicks Lập vi phạm -> enters Step 2 details -> confirms TV3_VIOLATION_CREATE
                allowViolationCreateCommand = true;
                main.Navigate("violations");
                var thuthuViolForm = (ThuVienDAU.Circulation.VP01.ViolationCalcForm)main.Shell.ActivePage!;
                var thuthuViolGrid = Field<DataGridView>(thuthuViolForm, "grid");
                var thuthuViolHistGrid = Field<DataGridView>(thuthuViolForm, "historyGrid");
                var thuthuViolNext = UiTheme.Descendants(thuthuViolForm).OfType<Button>().Single(b => b.Name == "violationNextButton");
                Pump(() => thuthuViolGrid.Rows.Count == 1 && thuthuViolHistGrid.Rows.Count == 2 && refreshBtn.Enabled, fixture);
                Check(thuthuViolHistGrid.Rows[1].Cells["Status"].Value?.ToString() == "Đã xử lý (PT #55)",
                    "ViolationCalcForm Tab 2 retains processed DA_XU_LY violations with clear status");
                thuthuViolGrid.CurrentCell = thuthuViolGrid.Rows[0].Cells[0];
                Application.DoEvents();
                thuthuViolNext.PerformClick();
                Application.DoEvents();
                var thuthuViolPrices = UiTheme.Descendants(thuthuViolForm).OfType<NumericUpDown>().ToArray();
                var thuthuViolConfirm = UiTheme.Descendants(thuthuViolForm).OfType<Button>().Single(b => b.Name == "save");
                var thuthuViolBack = UiTheme.Descendants(thuthuViolForm).OfType<Button>().Single(b => b.Name == "violationBackButton");
                Check(thuthuViolForm.UiStep == 2
                    && thuthuViolPrices.Length == 2
                    && thuthuViolPrices.All(n => n.Visible && n.Enabled)
                    && thuthuViolConfirm.Visible && thuthuViolConfirm.Text == "Xác nhận"
                    && thuthuViolBack.Visible && thuthuViolBack.Text == "Quay lại",
                    "ViolationCalcForm Step 2 shows Hình thức bồi thường, Giá, Chi phí, Căn cứ, Quay lại and Xác nhận for THU_THU");
                thuthuViolConfirm.PerformClick();
                Pump(() => requests.Any(r => r.Command == "TV3_VIOLATION_CREATE") && thuthuViolForm.UiStep == 1, fixture);
                Check(requests.Last(r => r.Command == "TV3_VIOLATION_CREATE").Payload is not null && thuthuViolForm.UiStep == 1,
                    "ViolationCalcForm Xác nhận submits TV3_VIOLATION_CREATE and returns to Step 1");
                allowViolationCreateCommand = false;
                allowStudyReserveCommand = false;
                allowStudyBorrowCommand = false;

                // Librarian can search titles and copies view-only without add/edit or double-click dialog
                main.Navigate("titles");
                var libTitlesForm = (TitleForm)main.Shell.ActivePage!;
                var libTitleGrid = UiTheme.Descendants(libTitlesForm).OfType<DataGridView>().Single();
                Pump(() => libTitleGrid.Rows.Count >= 1 && refreshBtn.Enabled, fixture);
                var libTitleBtns = UiTheme.Descendants(libTitlesForm).OfType<Button>().Where(b => b.Visible).Select(b => b.Text).ToArray();
                typeof(DataGridView).GetMethod("OnCellDoubleClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(libTitleGrid, new object[] { new DataGridViewCellEventArgs(0, 0) });
                Application.DoEvents();
                Check(libTitleBtns.Contains("Tìm kiếm")
                    && !libTitleBtns.Any(t => t.Contains("Thêm") || t.Contains("sửa"))
                    && !Application.OpenForms.Cast<Form>().Any(f => f is CatalogEditor),
                    "TitleForm opens view-only for THU_THU without add/edit buttons or double-click editor");

                main.Navigate("copies");
                var libCopiesForm = (CopyForm)main.Shell.ActivePage!;
                Pump(() => refreshBtn.Enabled, fixture);
                var libCopyBtns = UiTheme.Descendants(libCopiesForm).OfType<Button>().Where(b => b.Visible).Select(b => b.Text).ToArray();
                Check(libCopyBtns.Contains("Tìm kiếm")
                    && !libCopyBtns.Any(t => t.Contains("Thêm") || t.Contains("sửa")),
                    "CopyForm opens view-only for THU_THU without add/edit buttons");
            }

            // 16. Library manager opening/closing hours settings
            {
                allowOpeningHoursCommand = true;
                main.ShowLogin(baseSession with { Role = "QUAN_LY_THU_VIEN" });
                main.Navigate("settings");
                var settingsForm = (SystemAdministrationForm)main.Shell.ActivePage!;
                Pump(() => refreshBtn.Enabled && UiTheme.Descendants(settingsForm).OfType<CheckBox>().Any(c => c.Name == "openingOpen_ThuHai" && c.Checked), fixture);
                var settingsTabs = UiTheme.Descendants(settingsForm).OfType<TabControl>().Single(t => t.Name == "settingsTabs");
                Check(settingsTabs.TabPages.Cast<TabPage>().Select(t => t.Text).SequenceEqual(new[] { "Giờ mở/đóng cửa", "Ngày lễ/tết", "Quy tắc mượn" }),
                    "settings splits into Giờ mở/đóng cửa, Ngày lễ/tết, and Quy tắc mượn tabs");
                var sunOpen = UiTheme.Descendants(settingsForm).OfType<CheckBox>().Single(c => c.Name == "openingOpen_ChuNhat");
                Check(!sunOpen.Checked, "settings loads Sunday closed by default");
                sunOpen.Checked = true;
                var saveHoursBtn = UiTheme.Descendants(settingsForm).OfType<Button>().Single(b => b.Name == "saveOpeningHoursButton");
                saveHoursBtn.PerformClick();
                Pump(() => requests.Any(r => r.Command == "TV1_OPENING_HOURS_SAVE"), fixture);
                var hoursPayload = requests.Last(r => r.Command == "TV1_OPENING_HOURS_SAVE").Payload!.Value;
                Check(hoursPayload.GetProperty("days").GetArrayLength() == 7
                    && hoursPayload.GetProperty("days").EnumerateArray().Single(d => d.GetProperty("dayKey").GetString() == "ChuNhat").GetProperty("isOpen").GetBoolean(),
                    "settings saves 7-day opening hours over TV1_OPENING_HOURS_SAVE");
                allowOpeningHoursCommand = false;

                // Editable Quy tắc mượn tab
                allowBorrowRulesCommand = true;
                settingsTabs.SelectedIndex = 2;
                Application.DoEvents();
                Program.Capture(settingsForm, Path.Combine(output, "settings-rules.png"));
                var svMax = UiTheme.Descendants(settingsForm).OfType<NumericUpDown>().Single(n => n.Name == "ruleSvMaxBooks");
                var renewDays = UiTheme.Descendants(settingsForm).OfType<NumericUpDown>().Single(n => n.Name == "ruleRenewNormalDays");
                svMax.Value = 3;
                renewDays.Value = 12;
                var saveRulesBtn = UiTheme.Descendants(settingsForm).OfType<Button>().Single(b => b.Name == "saveBorrowRulesButton");
                saveRulesBtn.PerformClick();
                Pump(() => requests.Any(r => r.Command == "TV1_BORROW_RULES_SAVE"), fixture);
                var rulesPayload = requests.Last(r => r.Command == "TV1_BORROW_RULES_SAVE").Payload!.Value;
                Check(rulesPayload.GetProperty("studentMaxBooks").GetInt32() == 3
                    && rulesPayload.GetProperty("renewMaxNormalDays").GetInt32() == 12,
                    "settings saves borrow rules over TV1_BORROW_RULES_SAVE");
                allowBorrowRulesCommand = false;
            }

            // 17. Reading room removes library-entry card scan
            {
                main.ShowLogin(baseSession with { Role = "THU_THU" });
                main.Navigate("room");
                var roomForm = (ThuVienDAU.Circulation.PD01.ReadingRoomForm)main.Shell.ActivePage!;
                Pump(() => refreshBtn.Enabled, fixture);
                var scanInputsVisible = UiTheme.Descendants(roomForm).Any(c => c.Visible && c.Name is "_txtCardCode" or "_txtLocker" or "_txtNote" or "_btnScan");
                var roomGrid = Field<DataGridView>(roomForm, "_grid");
                Check(!scanInputsVisible && roomGrid.Visible,
                    "ReadingRoomForm hides library-entry card scan controls and shows reading room list");

                main.Navigate("return");
                var retPage = (ThuVienDAU.Circulation.LT02.ReturnForm)main.Shell.ActivePage!;
                Pump(() => refreshBtn.Enabled, fixture);
                var retGoViolBtn = UiTheme.Descendants(retPage).OfType<Button>().Single(b => b.Visible && b.Text == "Chuyển sang trang vi phạm");
                retGoViolBtn.PerformClick();
                Pump(() => main.Shell.CurrentRoute == "violations" && refreshBtn.Enabled, fixture);
                Check(main.Shell.CurrentRoute == "violations" && main.Shell.ActivePage is ThuVienDAU.Circulation.VP01.ViolationCalcForm,
                    "ReturnForm navigates to ViolationCalcForm via Chuyển sang trang vi phạm button");
            }

            main.ShowLogin(baseSession with { Role = "QUAN_TRI" });
            main.Navigate("provision");
            var provForm = (AccountProvisionForm)main.Shell.ActivePage!;
            Pump(() => refreshBtn.Enabled, fixture);
            var provRoleBox = Field<ComboBox>(provForm, "roleBox");
            Check(!provRoleBox.Items.Cast<object>().Any(x => string.Equals(x.ToString(), "DOC_GIA", StringComparison.Ordinal)),
                "AccountProvisionForm revokes DOC_GIA role option from QUAN_TRI");

            main.ShowLogin(baseSession with { Role = "DOC_GIA", ReaderId = 1 });
            bool passwordChangedVerified = false;
            customModalHandler = modal =>
            {
                var curBox = UiTheme.Descendants(modal).OfType<TextBox>().Single(t => t.Name == "currentPasswordBox");
                var newBox = UiTheme.Descendants(modal).OfType<TextBox>().Single(t => t.Name == "newPasswordBox");
                var cfmBox = UiTheme.Descendants(modal).OfType<TextBox>().Single(t => t.Name == "confirmPasswordBox");
                var savePwdBtn = UiTheme.Descendants(modal).OfType<Button>().Single(b => b.Name == "changePasswordSaveButton");
                curBox.Text = "matkhau-cu";
                newBox.Text = "matkhau-moi-123";
                cfmBox.Text = "khong-khop";
                savePwdBtn.PerformClick();
                Application.DoEvents();
                var errLbl = UiTheme.Descendants(modal).OfType<Label>().First(l => l.Text.Contains("chưa khớp"));
                Check(errLbl.Visible, "ChangePasswordDialog validates mismatched password confirmation");
                cfmBox.Text = "matkhau-moi-123";
                savePwdBtn.PerformClick();
                passwordChangedVerified = true;
            };
            allowPasswordChangeCommand = true;
            settingsBtn.PerformClick();
            Pump(() => passwordChangedVerified && requests.Any(r => r.Command == "AUTH_CHANGE_PASSWORD"), fixture);
            allowPasswordChangeCommand = false;
            customModalHandler = null;
            var pwdPayload = requests.Last(r => r.Command == "AUTH_CHANGE_PASSWORD").Payload!.Value;
            Check(pwdPayload.GetProperty("currentPassword").GetString() == "matkhau-cu"
                && pwdPayload.GetProperty("newPassword").GetString() == "matkhau-moi-123",
                "Cài đặt opens ChangePasswordDialog and sends AUTH_CHANGE_PASSWORD over TCP");

            main.Hide();

            File.WriteAllLines(Path.Combine(output, "results.txt"),
                new[] { "Workspace refresh & reader copy checks against isolated loopback TCP fixture (synthetic data only)." }.Concat(logs));
            Console.WriteLine($"PASS {logs.Count} workspace refresh & reader copy checks");
            }
        }
        finally
        {
            cancellation.Cancel();
            listener.Stop();
            try { fixture.GetAwaiter().GetResult(); }
            finally
            {
                if (originalConfig is null) File.Delete(configPath);
                else File.WriteAllBytes(configPath, originalConfig);

                try
                {
                    if (hadClipboardText && originalClipboardText is not null) Clipboard.SetText(originalClipboardText);
                    else if (originalClipboardObject is not null) Clipboard.SetDataObject(originalClipboardObject, true);
                }
                catch { }
            }
        }
    }

    private static object? BuildFixturePayload(TcpRequest request, JsonObject configJson, MarcItem marcItem, ReaderProfile[] readersData, bool return45Titles, bool returnManyDdc)
        => request.Command switch
        {
            "DATABASE_HEALTH" => new DatabaseConnectionInfo("8.0.36-fixture", "ThuVienDAU_Fixture"),
            "AUTH_CHANGE_PASSWORD" => new { changed = true },
            "AUTH_READER_ACCOUNTS" => Array.Empty<ReaderAccountItem>(),
            "AUTH_ACCOUNTS" => Array.Empty<AccountItem>(),
            "TV1_CONFIGURATION" => new SystemConfigurationInfo(configJson.ToJsonString(), Array.Empty<string>(), "cal-1"),
            "TV1_OPENING_HOURS_SAVE" => new SystemConfigurationInfo(configJson.ToJsonString(), Array.Empty<string>(), "cal-2"),
            "TV1_BORROW_RULES_SAVE" => new SystemConfigurationInfo(configJson.ToJsonString(), Array.Empty<string>(), "cal-3"),
            "TV1_AUDIT" => Array.Empty<AuditLogEntry>(),
            "TV1_BACKUP_LIST" => new BackupListResult("ThuVienDAU_Fixture", Array.Empty<BackupInfo>()),
            "TV1_READER_SEARCH" => BuildReaderSearch(request.Payload, readersData),
            "TV1_READER_FORM_OPTIONS" => new ReaderFormOptions(
                new[] { new ReaderFacultyOption(1, "CNTT", "Công nghệ thông tin") },
                new[] { new ReaderMajorOption("7480201", 1, "Công nghệ thông tin") }),
            "TV1_READER_UPDATE" => new ReaderProfile(1, "00235122", "Nguyễn Văn Ánh (Đã sửa)", "SINH_VIEN", "Công nghệ thông tin", "Công nghệ thông tin", "HOAT_DONG", false, null, "Khóa tạm thời để xác minh hồ sơ", 0, 0),
            "TV1_READER_IMPORT_PREVIEW" => new ReaderImportResult("batch-refresh", 1, 1, 0, 1, 0, false,
                new[] { new ReaderImportRowResult(2, "00235122", "TAO_MOI", null, "CAP_MOI") }, 1),
            "TV1_READER_REPORT" => new ReaderReportResult(2, 2, 2, false, Array.Empty<ReaderGroupCount>(),
                Array.Empty<ReaderGroupCount>(), Array.Empty<ReaderGroupCount>(), readersData, Array.Empty<AuditLogEntry>()),
            "TV2_DDC_LIST" => returnManyDdc
                ? new[]
                {
                    new DdcItem("004", null, "Tin học", "DDC23", false, null, null, Revision: "r1"),
                    new DdcItem("005", "004", "Lập trình, dữ liệu", "DDC23", false, null, null, Revision: "r2"),
                    new DdcItem("620", null, "Kỹ thuật", "DDC23", false, null, null, Revision: "r3"),
                    new DdcItem("624", "620", "Công trình dân dụng", "DDC23", false, null, null, Revision: "r4"),
                    new DdcItem("627", "620", "Thủy công", "DDC23", false, null, null, Revision: "r5"),
                    new DdcItem("658", null, "Quản lý chung", "DDC23", false, null, null, Revision: "r6"),
                    new DdcItem("700", null, "Nghệ thuật", "DDC23 tiếng Việt rút gọn", true, "Mục 700", null, Revision: "r7"),
                    new DdcItem("710", "700", "Quy hoạch, cảnh quan", "DDC23", false, null, null, Revision: "r8"),
                    new DdcItem("711", "710", "Quy hoạch khu vực", "DDC23", false, null, null, Revision: "r9"),
                    new DdcItem("720", "700", "Kiến trúc", "DDC23 tiếng Việt rút gọn", false, null, null, Revision: "r10"),
                    new DdcItem("740", "700", "Thiết kế, nghệ thuật", "DDC23", false, null, null, Revision: "r11"),
                    new DdcItem("747", "740", "Trang trí nội thất", "DDC23", false, null, null, Revision: "r12")
                }
                : new[]
                {
                    new DdcItem("700", null, "Nghệ thuật", "DDC23 tiếng Việt rút gọn", true, "Mục 700", null, Revision: "r1"),
                    new DdcItem("720", "700", "Kiến trúc", "DDC23 tiếng Việt rút gọn", false, null, null, Revision: "r2")
                },
            "TV2_TITLE_LIST" => return45Titles
                ? Enumerable.Range(1, 43).Select(i => new TitleItem(i, $"Tài liệu số {i:00}", "SACH", "004", "DA_DOI_CHIEU", $"Mục {i}")).ToArray()
                : new[] { new TitleItem(101, "Kiến trúc mạng máy tính", "SACH", "004", "DA_DOI_CHIEU", "Mục 004") },
            "TV2_MARC_GET" => marcItem,
            "TV2_COPY_LIST" => Array.Empty<CopyItem>(),
            "TV2_MAJOR_LIST" => new[] { new MajorItem("7480201", "Công nghệ thông tin"), new MajorItem("7220201", "Ngôn ngữ Anh") },
            "TV2_COURSE_LIST" => new[] { "K24", "K23", "K22" },
            "TV2_LOCATION_LIST" => new[] { new StorageLocationItem(1, "A1", "1"), new StorageLocationItem(2, "B2", "3") },
            "TV2_PROJECT_LIST" => new[]
            {
                new ProjectSummaryItem(101, "Thiết kế Bảo tàng Văn hóa Chăm", "DO_AN", "7580201", "Kỹ thuật xây dựng", "K23", "Nguyễn Văn Ánh (2351220001)", "TS. Trần Bình", 1),
                new ProjectSummaryItem(102, "Giải pháp thông gió nhà ở đô thị", "LUAN_VAN", "7480201", "Công nghệ thông tin", "K24", "Lê Hoàng Dũng (2451220003)", "PGS. Lê An", 0)
            },
            "TV2_PROJECT_GET" => new ProjectItem(101, "CNTT", "K23", Array.Empty<ProjectMember>(), Array.Empty<AttachmentItem>(), 1),
            "TV2_COPY_LOOKUP" => new CopyLookup(new CopyItem(1, 101, "DKCB-1", "BC-1", 1, "004 K", "SAN_SANG", "TOT", 50000m, DateOnly.FromDateTime(DateTime.Today)), false),
            "TV2_STOCK_LIST" => new TableResult(
                new[] { "IdKiemKe", "TenKiemKe", "TrangThai" },
                new[]
                {
                    new string?[] { "1", "Kiểm kê dự kiến", "DU_KIEN" },
                    new string?[] { "2", "Kiểm kê đang chạy", "DANG_KIEM" }
                }),
            "TV2_STOCK_DETAIL" => new TableResult(
                new[] { "IdChiTietKiemKe", "IdBanTaiLieu", "SoDangKyCaBiet", "KetQua" },
                new[]
                {
                    new string?[] { "1", "1", "DKCB-000001", "CHUA_KIEM" }
                }),
            "TV2_DISPOSAL_LIST" => new TableResult(
                new[] { "IdThanhLy", "IdBanTaiLieu", "SoDangKyCaBiet", "IdKiemKe", "LyDo", "TrangThai" },
                new[]
                {
                    new string?[] { "1", "1", "DKCB-000001", "2", "Hư hỏng", "DE_NGHI" }
                }),
            "TV2_REPORT" => new TableResult(new[] { "Nhom", "SoDau", "SoBan" }, Array.Empty<string?[]>()),
            "TV3_READER_LOOKUP" => (request.Payload?.TryGetProperty("keyword", out var kw) == true && kw.GetString() == "LOCKED-READER")
                ? new BorrowReaderLookup { ReaderId = 2, ReaderCode = "LOCKED-READER", FullName = "Độc giả bị khóa", ReaderType = "SINH_VIEN", ProfileStatus = "HOAT_DONG", CanBorrow = false, LockReason = "Quá hạn chưa trả", ActiveBorrowCount = 0, MaxBorrowLimit = 2, LoanDays = 10, UnpaidFineTotal = 0, OverdueCount = 0 }
                : new BorrowReaderLookup { ReaderId = 1, ReaderCode = "2351220001", FullName = "Nguyễn Minh An", ReaderType = "SINH_VIEN", ProfileStatus = "HOAT_DONG", CanBorrow = true, ActiveBorrowCount = 0, MaxBorrowLimit = 2, LoanDays = 10, UnpaidFineTotal = 0, OverdueCount = 0 },
            "TV3_COPY_LOOKUP" => (request.Payload?.TryGetProperty("keyword", out var ckw) == true ? ckw.GetString() : null) switch
            {
                "DKCB-OUT" => new BorrowCopyLookup { CopyId = 2, TitleId = 102, Barcode = "DKCB-OUT", RegistrationNumber = "DKCB-OUT", TitleName = "Cơ sở dữ liệu nâng cao (hết bản)", TitleType = "SACH", Status = "DANG_MUON", Condition = "TOT", LocationText = "A1 / 2", AvailableCopyCount = 0, ActiveLoanCopyCount = 1 },
                "DKCB-DOAN" => new BorrowCopyLookup { CopyId = 3, TitleId = 103, Barcode = "DKCB-DOAN", RegistrationNumber = "DKCB-DOAN", TitleName = "Đồ án tốt nghiệp mẫu", TitleType = "DO_AN", Status = "SAN_SANG", Condition = "TOT", LocationText = "Kệ ĐA / 1", AvailableCopyCount = 1, ActiveLoanCopyCount = 0 },
                _ => new BorrowCopyLookup { CopyId = 1, TitleId = 101, Barcode = "DKCB-0001", RegistrationNumber = "DKCB-0001", TitleName = "Giáo trình thử nghiệm", TitleType = "SACH", Status = "SAN_SANG", Condition = "TOT", LocationText = "A1 / 1", AvailableCopyCount = 1, ActiveLoanCopyCount = 0 }
            },
            "TV3_RESERVE_TITLE_LOOKUP" => new List<ReservationTitleLookup>
            {
                new() { TitleId = 102, TitleName = "Cơ sở dữ liệu nâng cao (hết bản)", TotalCopyCount = 1, AvailableCopyCount = 0, ActiveLoanCopyCount = 1, PendingReservationCount = 0 }
            },
            "TV3_RESERVE_LIST" => (request.Payload?.TryGetProperty("keyword", out var rkw) == true && rkw.GetString() == "DT-000077")
                ? new List<StudyReservationItem>
                {
                    new() { ReservationId = 77, ReservationCode = "DT-000077", ReaderId = 1, ReaderCode = "2351220001", ReaderName = "Nguyễn Minh An", TitleId = 102, TitleName = "Cơ sở dữ liệu nâng cao (hết bản)", BorrowPurpose = "THONG_THUONG", BorrowPurposeLabel = "Mượn thông thường", Status = "SAN_SANG_NHAN", StatusLabel = "Sách đã trả · Chờ lập phiếu mượn", AssignedCopyId = 2, AssignedRegistrationNumber = "DKCB-OUT", CreatedAt = DateTime.Now }
                }
                : new List<StudyReservationItem>(),
            "TV3_RESERVE_CREATE" => new StudyReservationItem { ReservationId = 77, ReservationCode = "DT-000077", ReaderId = 1, ReaderCode = "2351220001", ReaderName = "Nguyễn Minh An", TitleId = 102, TitleName = "Cơ sở dữ liệu nâng cao (hết bản)", BorrowPurpose = "THONG_THUONG", BorrowPurposeLabel = "Mượn thông thường", SemesterMonths = 0, Status = "CHO_SACH", StatusLabel = "Đang chờ sách trả", QueuePosition = 1, CreatedAt = DateTime.Now },
            "TV3_RESERVE_CONFIRM_LOAN" => new BorrowReceiptResult { LoanId = 56, ReaderId = 1, ReaderCode = "2351220001", ReaderName = "Nguyễn Minh An", BorrowedAt = DateTime.Today, BorrowPurpose = "THONG_THUONG", BorrowPurposeLabel = "Mượn thông thường", Items = new List<BorrowReceiptItem> { new() { DetailId = 2, Barcode = "DKCB-OUT", RegistrationNumber = "DKCB-OUT", TitleName = "Cơ sở dữ liệu nâng cao (hết bản)", DueDate = DateTime.Today.AddDays(10) } } },
            "TV3_RESERVE_CANCEL" => new StudyReservationItem { ReservationId = 77, ReservationCode = "DT-000077", ReaderId = 1, ReaderCode = "2351220001", ReaderName = "Nguyễn Minh An", TitleId = 102, TitleName = "Cơ sở dữ liệu nâng cao (hết bản)", SemesterMonths = 4, Status = "DA_HUY", StatusLabel = "Đã hủy", CreatedAt = DateTime.Now },
            "TV3_BORROW" => new BorrowReceiptResult { LoanId = 55, ReaderId = 1, ReaderCode = "2351220001", ReaderName = "Nguyễn Minh An", BorrowedAt = DateTime.Today, BorrowPurpose = "HOC_TAP_NGHIEN_CUU", BorrowPurposeLabel = "Học tập / nghiên cứu (1 học kỳ · 5 tháng)", SemesterMonths = 5, PurposeNote = "Nghiên cứu đề tài", Items = new List<BorrowReceiptItem> { new() { DetailId = 1, Barcode = "DKCB-0001", RegistrationNumber = "DKCB-0001", TitleName = "Giáo trình thử nghiệm", DueDate = DateTime.Today.AddMonths(5) } } },
            "TV3_RECEIPT" => (request.Payload?.TryGetProperty("kind", out var rkind) == true && rkind.GetString() == "RESERVATION")
                ? new ReceiptDocument("Phiếu đặt trước", new[] { "PHIẾU ĐẶT TRƯỚC TÀI LIỆU #DT-000077", "Độc giả: Nguyễn Minh An (2351220001)" })
                : new ReceiptDocument("Phiếu mượn", new[] { "PHIẾU MƯỢN #55", "Mục đích mượn: Học tập / nghiên cứu (1 học kỳ · 5 tháng)" }),
            "TV3_RENEW_LIST" => new List<RenewableLoanItem>
            {
                new() { DetailId = 1, LoanId = 1, ReaderId = 1, TitleId = 101, ReaderCode = "00235122", ReaderName = "Nguyễn Văn Ánh", ReaderType = "SINH_VIEN", Barcode = "BC-1", TitleName = "Mạng máy tính", DueDate = DateTime.Today.AddDays(3), RenewCount = 0, CanRenew = true }
            },
            "TV3_HISTORY" => new List<LoanHistoryRecord>(),
            "TV3_VIOLATION_CANDIDATES" => new List<ViolationCandidate>
            {
                new() { DetailId = 1, LoanId = 1, ReaderId = 1, ReaderCode = "00235122", ReaderName = "Nguyễn Văn Ánh", ReaderType = "SINH_VIEN", Barcode = "BC-1", TitleName = "Mạng máy tính", DueDate = DateTime.Today.AddDays(-3), DetailStatus = "DANG_MUON", RawOverdueDays = 3, ChargeableDays = 3, IsCalendarFinalized = true, ViolationType = "QUA_HAN", SuggestedAmount = 6000m, CalculationNote = "Quá hạn 3 ngày" }
            },
            "TV3_VIOLATION_CREATE" => new ViolationRecordResult { ViolationId = 88, ReaderCode = "00235122", ReaderName = "Nguyễn Văn Ánh", ViolationType = "QUA_HAN", Amount = 6000m, Status = "CHUA_XU_LY", Description = "Quá hạn 3 ngày" },
            "TV3_VIOLATION_LIST" => new List<ViolationLookupItem>
            {
                new() { ViolationId = 9, ReaderId = 1, ReaderCode = "00235122", ReaderName = "Nguyễn Văn Ánh", ViolationType = "QUA_HAN", Amount = 6000m, Status = "CHUA_XU_LY", CreatedAt = DateTime.Now, RegistrationNumber = "DKCB-000001", TitleName = "Mạng máy tính", Description = "Quá hạn" },
                new() { ViolationId = 10, ReaderId = 1, ReaderCode = "00235122", ReaderName = "Nguyễn Văn Ánh", ViolationType = "HONG_TRANG", Amount = 15000m, Status = "DA_XU_LY", ReceiptId = 55, CreatedAt = DateTime.Now, RegistrationNumber = "DKCB-000002", TitleName = "Cấu trúc dữ liệu", Description = "Đã thu" }
            },
            "TV3_UNPAID" => new List<UnpaidViolationItem>
            {
                new() { ViolationId = 9, ReaderId = 1, ReaderCode = "00235122", ReaderName = "Nguyễn Văn Ánh", ViolationType = "QUA_HAN", OverdueDays = 3, Amount = 6000m, Description = "Quá hạn", CreatedAt = DateTime.Now, Barcode = "BC-1", RegistrationNumber = "DKCB-000001", TitleName = "Mạng máy tính", Status = "CHUA_XU_LY" },
                new() { ViolationId = 10, ReaderId = 1, ReaderCode = "00235122", ReaderName = "Nguyễn Văn Ánh", ViolationType = "HONG_TRANG", OverdueDays = 0, Amount = 15000m, Description = "Đã thu tiền", CreatedAt = DateTime.Now, Barcode = "BC-2", RegistrationNumber = "DKCB-000002", TitleName = "Cấu trúc dữ liệu", Status = "DA_XU_LY", ReceiptId = 55 }
            },
            "TV3_VISITS" => new List<ReadingRoomVisitItem>(),
            "TV3_FEEDBACK_LIST" => new List<FeedbackItem>(),
            "TV3_STATISTICS" => new CirculationDashboardReport { ViewerName = "Kiểm thử", ViewerRole = "THU_THU", FromDate = DateTime.Today.AddDays(-7), ToDate = DateTime.Today },
            _ => throw new InvalidOperationException("Unhandled fixture command: " + request.Command)
        };

    private static ReaderSearchResult BuildReaderSearch(JsonElement? payload, ReaderProfile[] readersData)
    {
        var query = payload?.TryGetProperty("query", out var q) == true ? q.GetString() ?? "" : "";
        if (query == "khong-ton-tai") return new ReaderSearchResult(Array.Empty<ReaderProfile>());
        if (query == "43-doc-gia")
            return new ReaderSearchResult(Enumerable.Range(1, 43)
                .Select(i => new ReaderProfile(i, $"235122{i:0000}", $"Độc giả {i:00}", "SINH_VIEN", "CNTT", "KTPM", "HOAT_DONG", true, null, null, 0, 0))
                .ToArray());
        return new ReaderSearchResult(readersData);
    }

    private static void InvokeF5(MainForm main)
        => typeof(MainForm).GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(main, new object[] { new Message(), Keys.F5 });

    private static void LeftMouseDown(Control control, int x, int y)
        => typeof(Control).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(control, new object[] { new MouseEventArgs(MouseButtons.Left, 1, x, y, 0) });

    private static void RightMouseDown(Control control, int x, int y)
        => typeof(Control).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(control, new object[] { new MouseEventArgs(MouseButtons.Right, 1, x, y, 0) });

    private static bool IsMenuCancelledOnOpen(DataGridView grid)
    {
        var args = new CancelEventArgs();
        typeof(ToolStripDropDown).GetMethod("OnOpening", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(grid.ContextMenuStrip!, new object[] { args });
        return args.Cancel;
    }

    private static void ClickMenuItem(ContextMenuStrip menu, string text)
        => menu.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == text).PerformClick();

    private static void SendGridKey(DataGridView grid, Keys keys)
        => typeof(Control).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(grid, new object[] { new KeyEventArgs(keys) });

    private static T Field<T>(object source, string name)
        => (T)source.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(source)!;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void PumpWithDiag(Func<bool> done, Task fixture, Func<string> diag)
    {
        var limit = DateTime.UtcNow.AddSeconds(10);
        while (!done())
        {
            if (fixture.IsFaulted) fixture.GetAwaiter().GetResult();
            if (DateTime.UtcNow > limit) throw new TimeoutException("Workspace UI check timed out; " + diag() + "; open=" + string.Join(",", Application.OpenForms.Cast<Form>().Select(f => f.Text)));
            Application.DoEvents();
            Thread.Sleep(10);
        }
        Application.DoEvents();
    }
}
