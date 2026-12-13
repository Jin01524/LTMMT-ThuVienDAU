using ThuVienDAU.Forms;
using ThuVienDAU.Models;
using ThuVienDAU.Presentation;
using ThuVienDAU.Services;

internal static partial class Program
{
    private static void VerifyRoleMenus(string output)
    {
        Directory.CreateDirectory(output);
        var context = new SessionContext();
        var transport = new TcpCommandClient();
        var manager = new SessionInfo("layout-no-server", 1, null, "fixture-manager", "QUAN_LY_THU_VIEN", "Quản lý minh họa");
        context.Set(manager);
        using var main = new MainForm(new AuthenticationService(transport), context,
            new ReaderDirectoryService(transport), new SystemAdministrationClientService(transport),
            new ReaderReportClientService(transport), new ReaderImportClientService(transport), new DatabaseBackupClientService(transport));
        main.Shell.PageCreated += SuppressStartupIo;
        main.StartPosition = FormStartPosition.Manual;
        main.Location = new Point(-20000, -20000);
        main.Show();
        Application.DoEvents();
        var checks = 0;
        void Check(bool valid, string label)
        {
            if (!valid) throw new Exception(label);
            checks++; Console.WriteLine("PASS " + label);
        }
        Dictionary<string, UiNavButton> Links() => UiTheme.Descendants(main.Shell).OfType<UiNavButton>()
            .Where(button => button.Tag is string).ToDictionary(button => (string)button.Tag!);
        var links = Links();
        foreach (var route in WorkspaceRoutes.AllRoutes.Where(route => route.Group == "Phục vụ bạn đọc" && route.Id != "void-violation"))
        {
            Check(!links.ContainsKey(route.Id), "manager menu hides " + route.Id);
            var before = main.Shell.CurrentRoute;
            main.Navigate(route.Id);
            Check(main.Shell.CurrentRoute == before, "manager cannot navigate to hidden page " + route.Id);
        }
        Check(links.ContainsKey("void-violation"), "manager menu exposes void-violation");
        main.Navigate("void-violation"); Application.DoEvents();
        Check(main.Shell.ActivePage is ThuVienDAU.Circulation.VP03.VoidViolationForm && main.Shell.CurrentRoute == "void-violation",
            "manager can access VoidViolationForm cleanly");
        main.Navigate("home"); Application.DoEvents();
        Check(!UiTheme.Descendants(main.Shell).OfType<Button>().Any(button => button.AccessibleName == "Tài liệu"), "manager catalog entry group header is absent");
        foreach (var routeId in new[] { "titles", "marc", "ddc", "copies", "projects", "locations", "labels", "inventory" })
        {
            Check(!links.ContainsKey(routeId), "manager menu hides catalog entry " + routeId);
            var before = main.Shell.CurrentRoute;
            main.Navigate(routeId);
            Check(main.Shell.CurrentRoute == before, "manager cannot navigate to catalog entry " + routeId);
        }
        Check(new[] { "import", "disposal", "stock-report", "circulation-report" }.All(links.ContainsKey), "manager retains import, disposal and reporting menus");
        Capture(main.Shell, Path.Combine(output, "manager.png"));
        main.Navigate("import"); Application.DoEvents();
        Check(main.Shell.ActivePage is ReaderImportForm,
            "import menu opens ReaderImportForm cleanly");
        Capture(main.Shell, Path.Combine(output, "import.png"));
        main.ShowLogin(manager with { Role = "THU_THU" });
        links = Links();
        Check(new[] { "borrow", "reserve", "return", "renew", "history", "violations", "collection", "room", "titles", "copies" }.All(links.ContainsKey)
            && new[] { "marc", "ddc", "projects", "locations", "labels", "inventory" }.All(id => !links.ContainsKey(id)),
            "librarian retains service menus plus read-only titles/copies lookup while hiding cataloging entry routes");
        main.Navigate("titles"); Application.DoEvents();
        Check(main.Shell.ActivePage is ThuVienDAU.Catalog.TitleForm
            && UiTheme.Descendants(main.Shell.ActivePage).OfType<Button>().Any(b => b.Visible && b.Text == "Tìm kiếm")
            && !UiTheme.Descendants(main.Shell.ActivePage).OfType<Button>().Any(b => b.Visible && (b.Text.Contains("Thêm") || b.Text.Contains("sửa"))),
            "titles opens in read-only lookup mode for librarian");
        main.Navigate("copies"); Application.DoEvents();
        Check(main.Shell.ActivePage is ThuVienDAU.Catalog.CopyForm
            && UiTheme.Descendants(main.Shell.ActivePage).OfType<Button>().Any(b => b.Visible && b.Text == "Tìm kiếm")
            && !UiTheme.Descendants(main.Shell.ActivePage).OfType<Button>().Any(b => b.Visible && (b.Text.Contains("Thêm") || b.Text.Contains("sửa"))),
            "copies opens in read-only lookup mode for librarian");
        main.ShowLogin(manager with { Role = "BIEN_MUC" });
        Check(Links()["reader-accounts"].Text == "Tài khoản độc giả", "cataloguer menu clearly names reader account view");
        main.Navigate("reader-accounts"); Application.DoEvents();
        Check(main.Shell.ActivePage is ReaderAccountForm
            && !UiTheme.Descendants(main.Shell.ActivePage).OfType<Button>().Any(b => b.Visible && (b.Text.Contains("Khóa") || b.Text.Contains("Mở"))),
            "reader account menu opens view-only page for cataloguer without lock/unlock controls");
        Capture(main.Shell, Path.Combine(output, "reader-accounts.png"));
        main.ShowLogin(manager with { Role = "DOC_GIA", ReaderId = 1 });
        links = Links();
        Check(links.ContainsKey("feedback") && !links.ContainsKey("reader-accounts") && !links.ContainsKey("borrow") && !links.ContainsKey("provision"), "reader session exposes feedback and hides staff operations");
        main.Navigate("feedback"); Application.DoEvents();
        Check(main.Shell.CurrentRoute == "feedback", "reader can open feedback workspace after shared login");
        Capture(main.Shell, Path.Combine(output, "reader.png"));
        Console.WriteLine($"PASS {checks} role menu checks (native UI only; no database writes)");
    }
}
