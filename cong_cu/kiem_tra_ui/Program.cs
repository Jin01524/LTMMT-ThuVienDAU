using System.ComponentModel;
using System.Reflection;
using ThuVienDAU.Forms;
using ThuVienDAU.Models;
using ThuVienDAU.Presentation;
using ThuVienDAU.Services;

internal static partial class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);Application.SetDefaultFont(UiTheme.Font());
        var root=Directory.GetCurrentDirectory();
        if(!File.Exists(Path.Combine(root,"ThuVienDAU.sln")))throw new InvalidOperationException("Chạy công cụ kiểm thử từ thư mục gốc dự án LTMMT.");
        var output=Path.Combine(root,"outputs/kiem_thu_ui_native");Directory.CreateDirectory(output);
        if(args.Contains("--login")){RenderLogin(output);return;}
        if(args.Contains("--smoke")){UiSmoke.Run(output);return;}
        if(args.Contains("--holidays")){HolidayUiSmoke.Run(Path.Combine(root,".tooling/holiday-calendar-20261210/ui"));return;}
        if(args.Contains("--workspace")){WorkspaceRefreshAndCopyChecks.Run(Path.Combine(root,".tooling/workspace-refresh-copy/ui"));return;}
        if(args.Contains("--roles")){VerifyRoleMenus(Path.Combine(root,".tooling/role-menu-ui"));return;}
        var log=new List<string>();var transport=new TcpCommandClient();var context=new SessionContext();
        var session=new SessionInfo("layout-test-no-authentication",1,null,"layout.fixture","QUAN_LY_THU_VIEN","Cán bộ minh họa");context.Set(session);
        using var main=new MainForm(new AuthenticationService(transport),context,new ReaderDirectoryService(transport),new SystemAdministrationClientService(transport),new ReaderReportClientService(transport),new ReaderImportClientService(transport),new DatabaseBackupClientService(transport));
        main.Shell.PageCreated+=SuppressStartupIo;
        var lastProgress=DateTime.UtcNow;
        using var watchdog=new System.Windows.Forms.Timer{Interval=1000};watchdog.Tick+=(_,_)=>
        {
            if(DateTime.UtcNow-lastProgress<TimeSpan.FromSeconds(20))return;
            Console.Error.WriteLine("UI TIMEOUT: "+string.Join(" | ",Application.OpenForms.Cast<Form>().Select(f=>$"{f.GetType().Name}:{f.Text}:modal={f.Modal}")));
            foreach(var dialog in Application.OpenForms.Cast<Form>().Where(f=>f.Modal).ToArray())dialog.DialogResult=DialogResult.Cancel;
            throw new TimeoutException("Native render took more than 20 seconds; see open-form diagnostics.");
        };watchdog.Start();
        main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-20000,-20000);main.Show();Application.DoEvents();
        var create=typeof(MainForm).GetMethod("CreatePage",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var routes=args.Length>0?args: new[]{"home","borrow","reserve","return","renew","history","readers","import","titles","ddc","marc","copies","locations","projects","labels","inventory","disposal","violations","void-violation","collection","room","feedback","reader-report","stock-report","circulation-report","settings","audit","backup","help","connection"};
        foreach(var route in routes)
        {
            var renderRole=WorkspaceRoutes.CanUse(route,session.Role)?session.Role:WorkspaceRoutes.Get(route).Roles.FirstOrDefault(role=>WorkspaceRoutes.CanUse(route,role));
            if(renderRole is null){log.Add("SKIP route hidden for every role: "+route);continue;}
            main.ShowLogin(session with{Role=renderRole});
            lastProgress=DateTime.UtcNow;
            Console.WriteLine("OPEN "+route);
            // Call the same shell/factory directly so a construction exception fails the harness,
            // instead of opening the application's user-facing error dialog.
            main.Shell.ShowPage(route,()=>(Form)create.Invoke(main,new object[]{route})!);Application.DoEvents();main.PerformLayout();
            if(main.Shell.ActivePage is not StyledForm page)throw new Exception("Native page missing: "+route);
            if(page.Controls.Count==0)throw new Exception("Empty native page: "+route);
            Console.WriteLine($"SURFACE {main.Shell.Width}x{main.Shell.Height}; disposed={main.IsDisposed}; visible={main.Visible}; page={page.Width}x{page.Height}");
            using var image=new Bitmap(main.Shell.Width,main.Shell.Height);main.Shell.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));image.Save(Path.Combine(output,route+".png"));
            log.Add("PASS native controls rendered "+route);Console.WriteLine(log[^1]);
        }
        if(args.Length==0)
        {
            foreach(var role in new[]{"QUAN_LY_THU_VIEN","THU_THU","BIEN_MUC","QUAN_TRI","DOC_GIA"})
            {
                var roleSession=session with{Role=role};main.ShowLogin(roleSession);
                foreach(var route in WorkspaceRoutes.AllRoutes.Where(r=>WorkspaceRoutes.CanUse(r.Id,role)).Select(r=>r.Id))
                {
                    main.Shell.ShowPage(route,()=>(Form)create.Invoke(main,new object[]{route})!);Application.DoEvents();
                    if(main.Shell.CurrentRoute!=route)throw new Exception("Missing role route: "+role+"/"+route);
                    lastProgress=DateTime.UtcNow;
                    if(route is "reader-accounts" or "provision"){Console.WriteLine($"CAPTURE {role}/{route}: {main.Shell.Size}, disposed={main.IsDisposed}, page={main.Shell.ActivePage?.GetType().Name}");Capture(main.Shell,Path.Combine(output,route+".png"));}
                }
                var forbidden=WorkspaceRoutes.AllRoutes.FirstOrDefault(r=>!WorkspaceRoutes.CanUse(r.Id,role));
                if(forbidden is not null){var before=main.Shell.CurrentRoute;main.Navigate(forbidden.Id);if(main.Shell.CurrentRoute!=before)throw new Exception("Forbidden route opened");}
                log.Add("PASS native route access "+role);
            }
            main.ShowLogin(session);
            foreach(var size in new[]{(1366,768),(1280,720),(1024,650)})
            {
                main.ClientSize=UiTheme.Size(size.Item1,size.Item2);
                foreach(var route in new[]{"home","borrow","ddc","marc","projects","inventory","disposal","settings"})
                {
                    main.ShowLogin(session with{Role=route=="borrow"?"THU_THU":session.Role});
                    main.Shell.ShowPage(route,()=>(Form)create.Invoke(main,new object[]{route})!);Application.DoEvents();
                    var page=main.Shell.ActivePage!;
                    if(UiTheme.Descendants(page).OfType<Panel>().Any(c=>c.Name=="PageScroll"&&c.HorizontalScroll.Visible))throw new Exception("Unexpected page horizontal scroll: "+route);
                    var footer=UiTheme.Descendants(page).FirstOrDefault(c=>c.Name=="PageFooter");
                    if(footer is not null && (footer.Bottom>page.ClientSize.Height+1 || footer.Height<UiTheme.Px(60)))throw new Exception("Footer clipped: "+route);
                    var actions=footer is null?null:UiTheme.Descendants(footer).FirstOrDefault(c=>c.Name=="FooterActions");
                    if(actions is not null && actions.Right>footer!.ClientSize.Width+1)throw new Exception("Footer actions clipped: "+route);
                }
                log.Add($"PASS native layouts {size.Item1}x{size.Item2} at {UiTheme.ScaleFactor*100}% system DPI");
            }
            main.ClientSize=UiTheme.Size(1366,768);main.ShowLogin(session);main.Navigate("home");Application.DoEvents();Capture(main.Shell,Path.Combine(output,"home.png"));main.Navigate("projects");Application.DoEvents();Capture(main.Shell,Path.Combine(output,"projects.png"));main.Navigate("import");Application.DoEvents();Capture(main.Shell,Path.Combine(output,"menu-phang.png"));
            using var login=new LoginForm(new AuthenticationService(transport),new SessionContext());login.StartPosition=FormStartPosition.Manual;login.Location=new Point(-20000,-20000);login.Show();Application.DoEvents();Capture(login,Path.Combine(output,"login.png"));login.Hide();
            using var editor=new ThuVienDAU.Catalog.CatalogEditor("Hồ sơ đầu tài liệu");
            var fields=Enumerable.Range(1,7).Select(i=>editor.TextField("Trường thử "+i,"Giá trị "+i,100)).ToArray();
            editor.Hint("Dữ liệu kiểm thử bố cục; không ghi vào cơ sở dữ liệu.");editor.StartPosition=FormStartPosition.Manual;editor.Location=new Point(-20000,-20000);editor.Show();Application.DoEvents();
            if(fields.Any(f=>!f.Visible || f.IsDisposed || !editor.Contains(f)))throw new Exception("Catalog editor lost a field during two-column reflow");
            if(UiTheme.Descendants(editor).OfType<Panel>().Any(c=>c.Name=="PageScroll"&&c.HorizontalScroll.Visible))throw new Exception("Editor horizontal scrollbar");
            Capture(editor,Path.Combine(output,"editor.png"));editor.Hide();log.Add("PASS login render and all 7 catalog editor fields retained");
        }
        foreach(var item in log)Console.WriteLine(item);
        File.WriteAllLines(Path.Combine(output,"ket_qua.txt"),new[]{"Native WinForms construction/render only. Startup API loading suppressed; no real authentication/DB or business transaction is asserted."}.Concat(log));main.Hide();
    }
    private static void RenderLogin(string output)
    {
        using var login=new LoginForm(new AuthenticationService(new TcpCommandClient()),new SessionContext());
        login.ShowInTaskbar=false;login.StartPosition=FormStartPosition.Manual;login.Location=new Point(-20000,-20000);login.Show();
        var results=new List<string>();
        foreach(var size in new[]{(1220,740),(1120,700),(960,640)})
        {
            login.ClientSize=UiTheme.Size(size.Item1,size.Item2);Application.DoEvents();
            var controls=UiTheme.Descendants(login).ToArray();var submit=controls.OfType<Button>().Single(b=>b.Name=="login-submit");
            foreach(var fieldName in new[]{"login-name","login-password"})
            {
                var field=controls.OfType<TextBox>().Single(t=>t.Name==fieldName).Parent!.Parent!;
                if(field.Width!=submit.Width || field.PointToScreen(Point.Empty).X!=submit.PointToScreen(Point.Empty).X)throw new Exception("Login button and input outline are not aligned");
            }
            Capture(login,Path.Combine(output,size.Item1==1220?"login.png":$"login-{size.Item1}.png"));
            if(controls.OfType<Panel>().Any(panel=>panel.AutoScroll&&panel.HorizontalScroll.Visible))throw new Exception("Login has horizontal overflow");
            results.Add($"PASS login render {size.Item1}x{size.Item2}, button aligned with both input outlines");
        }
        File.WriteAllLines(Path.Combine(output,"kiem_tra_dang_nhap.txt"),results);foreach(var result in results)Console.WriteLine(result);
    }

    internal static void Capture(Control surface,string path){using var bitmap=new Bitmap(surface.Width,surface.Height);surface.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(path);}
    private static void SuppressStartupIo(Form form)
    {
        var events=(EventHandlerList)typeof(Component).GetProperty("Events",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(form)!;
        foreach(var field in typeof(Form).GetFields(BindingFlags.Static|BindingFlags.NonPublic).Where(f=>f.Name.Contains("shown",StringComparison.OrdinalIgnoreCase)||f.Name.Contains("load",StringComparison.OrdinalIgnoreCase)))
        {var key=field.GetValue(null);if(key is not null&&events[key] is Delegate handler)events.RemoveHandler(key,handler);}
        // Reparenting/formatting a ComboBox can raise SelectedIndexChanged. In this
        // render-only harness suppress original auto-query handlers as well; UI
        // interactions are verified separately against a loopback TCP fixture.
        foreach(var combo in UiTheme.Descendants(form).OfType<ComboBox>())
        {
            var handlers=(EventHandlerList)typeof(Component).GetProperty("Events",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(combo)!;
            for(Type? type=combo.GetType();type is not null;type=type.BaseType)
                foreach(var field in type.GetFields(BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Where(f=>f.Name.Contains("selectedindexchanged",StringComparison.OrdinalIgnoreCase)))
                {var key=field.GetValue(null);if(key is not null&&handlers[key] is Delegate handler)handlers.RemoveHandler(key,handler);}
        }
    }
}
