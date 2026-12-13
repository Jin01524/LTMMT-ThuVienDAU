using ThuVienDAU.Models;
using ThuVienDAU.Services;
using ThuVienDAU.Catalog;
using ThuVienDAU.Circulation.LT01;
using ThuVienDAU.Circulation.LT02;
using ThuVienDAU.Circulation.LT03;
using ThuVienDAU.Circulation.LT04;
using ThuVienDAU.Circulation.VP01;
using ThuVienDAU.Circulation.VP02;
using ThuVienDAU.Circulation.VP03;
using ThuVienDAU.Circulation.PD01;
using ThuVienDAU.Circulation.PH01;
using ThuVienDAU.Circulation.BC03;

namespace ThuVienDAU.Forms;

public partial class MainForm : StyledForm, IMainView
{
    private readonly AuthenticationService? authenticationService;
    private readonly ReaderDirectoryService? readerDirectoryService;
    private readonly SystemAdministrationClientService? systemAdministrationService;
    private readonly ReaderReportClientService? readerReportService;
    private readonly ReaderImportClientService? readerImportService;
    private readonly DatabaseBackupClientService? databaseBackupService;
    private readonly SessionContext? sessionContext;
    private bool refreshingWorkspace;
    public SessionInfo? CurrentSession => sessionContext?.Current;
    public UiShell Shell => shell;
    public event EventHandler? ConnectionCheckRequested;

    public MainForm(AuthenticationService? authenticationService=null, SessionContext? sessionContext=null,
        ReaderDirectoryService? readerDirectoryService=null, SystemAdministrationClientService? systemAdministrationService=null,
        ReaderReportClientService? readerReportService=null, ReaderImportClientService? readerImportService=null,
        DatabaseBackupClientService? databaseBackupService=null)
    {
        this.authenticationService=authenticationService;this.sessionContext=sessionContext;
        this.readerDirectoryService=readerDirectoryService;this.systemAdministrationService=systemAdministrationService;
        this.readerReportService=readerReportService;this.readerImportService=readerImportService;this.databaseBackupService=databaseBackupService;
        InitializeComponent();shell.NavigationRequested+=Navigate;shell.LogoutRequested+=async()=>await LogoutAsync();
        shell.RefreshRequested+=async()=>await RefreshCurrentWorkspaceAsync();
        shell.SettingsRequested+=OpenChangePasswordDialog;
        shell.SetSession(sessionContext?.Current);Navigate("home");
    }
    private void OpenChangePasswordDialog()
    {
        if(IsDisposed||CurrentSession is not { } session||authenticationService is null)return;
        using var dialog=new ChangePasswordDialog(authenticationService,session);
        dialog.ShowDialog(this);
    }
    public void ShowLogin(SessionInfo session)
    {
        sessionContext?.Set(session);shell.SetSession(session);Navigate("home");
        shell.SetStatus("Đã đăng nhập: "+session.DisplayName+" · "+UiText.Display(session.Role));
    }
    public void Navigate(string route)
    {
        if(IsDisposed)return;
        if(CurrentSession is not null&&!WorkspaceRoutes.CanUse(route,CurrentSession.Role))return;
        try{shell.ShowPage(route,()=>CreatePage(route));}
        catch(Exception ex) when(ex is InvalidOperationException or ArgumentException){UiDialog.Show(this,ex.Message,"Không mở được chức năng",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    public async Task RefreshCurrentWorkspaceAsync()
    {
        if(refreshingWorkspace||IsDisposed||shell.ActivePage is not StyledForm page)return;
        var route=shell.CurrentRoute;
        if(CurrentSession is not null&&!WorkspaceRoutes.CanUse(route,CurrentSession.Role))return;
        if(!page.Enabled||page.UseWaitCursor){shell.SetStatus("Đang xử lý. Vui lòng chờ trước khi làm mới.");return;}
        refreshingWorkspace=true;shell.SetRefreshBusy(true);
        try
        {
            if(page.RefreshDiscardsChanges&&UiDialog.Show(this,"Màn hình có nội dung chưa lưu. Làm mới sẽ bỏ những thay đổi đó. Tiếp tục?","Làm mới màn hình",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            if(route=="connection") { ConnectionCheckRequested?.Invoke(this,EventArgs.Empty);return; }
            if(page.CanRefreshWorkspace)await page.RefreshWorkspaceAsync();
            else shell.ReloadPage(route,()=>CreatePage(route));
            if(!IsDisposed)shell.SetStatus("Đã yêu cầu tải lại: "+WorkspaceRoutes.Get(route).Title);
        }
        catch(Exception ex) when(ex is IOException or InvalidOperationException or ArgumentException or System.Net.Sockets.SocketException or OperationCanceledException)
        {if(!IsDisposed)UiDialog.Show(this,ex.Message,"Không làm mới được màn hình",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        finally{refreshingWorkspace=false;if(!IsDisposed)shell.SetRefreshBusy(false);}
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
    {
        if(keyData==Keys.F5){_ = RefreshCurrentWorkspaceAsync();return true;}
        return base.ProcessCmdKey(ref msg,keyData);
    }
    private Form CreatePage(string route)
    {
        if(route=="home")return new HomePage(CurrentSession,Navigate);
        if(route=="help")return new HelpPage();
        if(route=="connection")return new ConnectionPage(()=>ConnectionCheckRequested?.Invoke(this,EventArgs.Empty));
        var session=CurrentSession??throw new InvalidOperationException("Cần đăng nhập trước khi sử dụng chức năng này.");
        var context=sessionContext!;
        Form form=route switch
        {
            "borrow"=>new BorrowForm(session),"reserve"=>new ReserveForm(session),"return"=>new ReturnForm(session),"renew"=>new RenewForm(session),"history"=>new LoanHistoryForm(session),
            "violations"=>new ViolationCalcForm(session),"collection"=>new FineReceiptForm(session),"void-violation"=>new VoidViolationForm(session),"room"=>new ReadingRoomForm(session),"feedback"=>new FeedbackForm(session),"circulation-report"=>new CirculationStatsForm(session),
            "titles"=>new TitleForm(session.SessionId,session.Role=="THU_THU"),"ddc"=>new DdcForm(session.SessionId),"marc"=>new MarcForm(session.SessionId),"copies"=>new CopyForm(session.SessionId,session.Role=="THU_THU"),"locations"=>new LocationForm(session.SessionId),"projects"=>new ProjectForm(session.SessionId),"labels"=>new LabelForm(session.SessionId),"inventory"=>new StocktakeForm(session.SessionId),"disposal"=>new DisposalForm(session.SessionId),"stock-report"=>new StockReportForm(session.SessionId),
            "readers"=>new ReaderDirectoryForm(readerDirectoryService??throw Missing(),context),"reader-accounts"=>new ReaderAccountForm(authenticationService??throw Missing(),context),"provision"=>new AccountProvisionForm(authenticationService??throw Missing(),context),
            "import"=>new ReaderImportForm(readerImportService??throw Missing(),context),"reader-report"=>new ReaderReportForm(readerReportService??throw Missing(),context),"settings" or "audit"=>new SystemAdministrationForm(systemAdministrationService??throw Missing(),context),"backup"=>new DatabaseBackupForm(databaseBackupService??throw Missing(),context),
            _=>throw new InvalidOperationException("Không tìm thấy chức năng.")
        };
        form.AccessibleDescription=session.Role;return form;
    }
    private static InvalidOperationException Missing()=>new("Dịch vụ client chưa được khởi tạo. Mở ứng dụng từ màn hình đăng nhập.");
    private async Task LogoutAsync()
    {
        try{if(authenticationService is not null&&CurrentSession is not null)await authenticationService.LogoutAsync(CurrentSession.SessionId);}
        catch(Exception ex) when(ex is IOException or System.Net.Sockets.SocketException or OperationCanceledException or InvalidOperationException){UiDialog.Show(this,"Đã đóng phiên trên máy này. Có thể chưa ghi đủ nhật ký máy chủ: "+ex.Message,"Đăng xuất",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        finally{sessionContext?.Clear();Close();}
    }
    void IMainView.ShowConnectionCheckStarted(){shell.SetConnectionBusy(true);shell.SetStatus("Đang kiểm tra kết nối máy chủ và MySQL…");}
    void IMainView.ShowConnectionCheckSucceeded(DatabaseConnectionInfo info){shell.SetConnection(true);shell.SetStatus("Đã kết nối MySQL · "+info.DatabaseName);UiDialog.Show(this,$"Kết nối thành công.\nMySQL: {info.ServerVersion}\nCSDL: {info.DatabaseName}","Kiểm tra kết nối",MessageBoxButtons.OK,MessageBoxIcon.Information);}
    void IMainView.ShowConnectionCheckFailed(string message){shell.SetConnection(false);shell.SetStatus("Kết nối chưa thành công.");UiDialog.Show(this,message,"Kiểm tra kết nối",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    void IMainView.ShowConnectionConfigurationError(string message){shell.SetConnection(false);shell.SetStatus("Cần kiểm tra cấu hình kết nối.");UiDialog.Show(this,message,"Cấu hình hệ thống",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    void IMainView.EnableConnectionCheck(){shell.SetConnectionBusy(false);}
}
