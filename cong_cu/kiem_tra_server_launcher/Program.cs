using System.Net;
using System.Net.Sockets;
using System.Reflection;
using ThuVienDAU.ServerLauncher;

internal static partial class Program
{
    private static int checks;
    private static Exception? failure;
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Control.CheckForIllegalCrossThreadCalls = true;
        var config = Path.Combine(AppContext.BaseDirectory, "appsettings.local.json");
        var previous = File.Exists(config) ? File.ReadAllBytes(config) : null;
        using var runner = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
        runner.Shown += async (_, _) =>
        {
            using var form = new ServerLauncherForm(loadConfiguration: false)
            { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), ShowInTaskbar = false };
            form.Show();
            try
            {
                if(args.Length > 0) await TestSuccessfulStartup(form, int.Parse(args[0]));
                await TestAsync(form);
            }
            catch (Exception ex) { failure = ex; }
            finally
            {
                form.Close();
                for (var i=0;i<300 && !form.IsDisposed;i++) await Task.Delay(100);
                runner.Close();
            }
        };
        try { Application.Run(runner); }
        finally { if (previous is null) File.Delete(config); else File.WriteAllBytes(config, previous); }
        if (failure is not null) { Console.Error.WriteLine(failure); Environment.ExitCode = 1; }
        else Console.WriteLine($"PASS {checks} launcher UI checks");
    }
    private static IEnumerable<Control> Descendants(Control c)
    {
        foreach (Control child in c.Controls) { yield return child; foreach (var nested in Descendants(child)) yield return nested; }
    }
    private static T Find<T>(Form form, string name) where T : Control => Descendants(form).OfType<T>().Single(c => c.Name == name);
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        checks++; Console.WriteLine("PASS " + message);
    }
    private static async Task WaitAsync(Func<bool> ready)
    {
        for (var i=0;i<300 && !ready();i++) await Task.Delay(100);
        Check(ready(), "UI operation completed within 30 seconds");
    }
    private static async Task TestAsync(ServerLauncherForm form)
    {
        var folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../.tooling/server-launcher-ui")); Directory.CreateDirectory(folder);
        foreach(var size in new[] { new Size(1100,790), new Size(944,681) })
        {
            form.ClientSize=size; await Task.Delay(250);
            foreach(var name in new[] {"mysql-host","mysql-port","mysql-database","mysql-user","mysql-password","mysql-ssl","tcp-host","tcp-port","initial-admin-name","initial-admin-password","start-server","stop-server","server-log"})
            {
                var c=Descendants(form).Single(c=>c.Name==name); var rect=form.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
                Check(rect.Left>=0 && rect.Top>=0 && rect.Right<=form.ClientSize.Width && rect.Bottom<=form.ClientSize.Height, $"{size.Width}x{size.Height} {name} stays within client area");
            }
            using var bitmap=new Bitmap(form.Width,form.Height);form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(Path.Combine(folder,$"launcher-{size.Width}.png"));
        }
        Check(Find<TextBox>(form,"mysql-password").UseSystemPasswordChar && Find<TextBox>(form,"initial-admin-password").UseSystemPasswordChar,"both password inputs are masked");
        var start=Find<Button>(form,"start-server");var stop=Find<Button>(form,"stop-server");var host=Find<TextBox>(form,"tcp-host");
        host.Text="invalid-ip";start.PerformClick();await Task.Delay(100);
        Check(start.Enabled && !stop.Enabled && Find<Label>(form,"startup-message").Text.Contains("IP"),"invalid TCP address rejected without starting");
        host.Text="127.0.0.1";
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();var port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
        Find<NumericUpDown>(form,"mysql-port").Value=port;
        Find<TextBox>(form,"mysql-host").Text="127.0.0.1";
        Find<TextBox>(form,"mysql-user").Text="launcher_fixture_dummy";
        Find<TextBox>(form,"mysql-password").Text="PRIVATE_UI_TEST_PASSWORD";
        Find<TextBox>(form,"mysql-database").Text="UI_FIXTURE_NEVER_CREATED";
        Find<TextBox>(form,"initial-admin-password").Text="PRIVATE_ADMIN_TEST_PASSWORD";
        start.PerformClick();
        Check(!start.Enabled && stop.Enabled,"starting disables duplicate start and enables stop");
        start.PerformClick(); // Disabled button must not queue another attempt.
        await WaitAsync(()=>start.Enabled);
        Check(!stop.Enabled,"failed MySQL connection returns UI to idle");
        await Task.Delay(200);
        var log=Find<RichTextBox>(form,"server-log");
        Check(!log.Text.Contains("PRIVATE_UI_TEST_PASSWORD") && !log.Text.Contains("PRIVATE_ADMIN_TEST_PASSWORD"),"connection errors do not reveal passwords");
        Check(Find<Label>(form,"startup-message").Text.Contains("MySQL"),"connection failure has actionable MySQL message");
        Check(Find<TextBox>(form,"initial-admin-password").Text.Length==0,"initial administrator password is cleared after attempt");
        typeof(ServerLauncherForm).GetMethod("Enqueue",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(form,["THỬ", "PRIVATE_UI_TEST_PASSWORD"]);
        await Task.Delay(200);
        Check(!log.Text.Contains("PRIVATE_UI_TEST_PASSWORD"),"log queue redacts captured password values");
        Find<Button>(form,"clear-log").PerformClick();Check(log.TextLength==0,"clear-log action only clears visible log");
        start.PerformClick();stop.PerformClick();await WaitAsync(()=>start.Enabled);
        Check(!stop.Enabled,"stop during startup cancels and allows retry");
        start.PerformClick();form.Close();await WaitAsync(()=>form.IsDisposed);
        Check(form.IsDisposed,"closing during startup waits for shutdown and disposes safely");
    }
}
