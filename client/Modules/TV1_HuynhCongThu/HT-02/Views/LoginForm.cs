using ThuVienDAU.Models;
using ThuVienDAU.Services;

namespace ThuVienDAU.Forms;

public sealed partial class LoginForm : StyledForm
{
    private readonly AuthenticationService authenticationService;
    private readonly SessionContext sessionContext;

    public LoginForm(AuthenticationService authenticationService, SessionContext sessionContext)
    {
        this.authenticationService = authenticationService;
        this.sessionContext = sessionContext;
        InitializeUi();
    }

    private TextBox usernameBox = null!;
    private TextBox passwordBox = null!;
    private Label statusLabel = null!;
    private Button loginButton = null!;

    private void InitializeUi()
    {
        Text="Đăng nhập · Thư viện DAU";ClientSize=UiTheme.Size(1220,740);MinimumSize=UiTheme.Size(960,640);
        StartPosition=FormStartPosition.CenterScreen;BackColor=UiTheme.Canvas;
        usernameBox=new TextBox{Name="login-name",MaxLength=100};passwordBox=new TextBox{Name="login-password",UseSystemPasswordChar=true,MaxLength=256};
        statusLabel=Ui.Label("",13,false,50);statusLabel.ForeColor=UiTheme.Primary;statusLabel.Visible=false;
        statusLabel.TextChanged+=(_,_)=>{statusLabel.Visible=!string.IsNullOrWhiteSpace(statusLabel.Text);statusLabel.Parent?.PerformLayout();};
        loginButton=Ui.AsyncButton("Đăng nhập",LoginAsync,true);loginButton.AutoSize=false;loginButton.Name="login-submit";

        var logo=new PictureBox{Image=UiTheme.Logo,SizeMode=PictureBoxSizeMode.Zoom,Size=UiTheme.Size(88,88),AccessibleName="Logo Đại học Kiến trúc Đà Nẵng"};
        var logoRow=new Panel{Height=UiTheme.Px(88),BackColor=Color.Transparent};logoRow.Controls.Add(logo);
        var welcome=WrappingLabel("WELCOME TO THƯ VIỆN DAU",30,true);welcome.Name="login-welcome";welcome.ForeColor=ColorTranslator.FromHtml("#111827");
        var description=WrappingLabel("Thư viện có nguồn tài liệu phong phú và đa dạng, với gần 24.000 bản sách in, hơn 9000 biểu ghi tài liệu điện tử, luận văn, khóa luận tốt nghiệp, đĩa CD, báo - tạp chí chuyên ngành,... Tài liệu của Thư viện được cập nhật và bổ sung thường xuyên để đảm bảo phù hợp với chương trình đào tạo. Ngoài ra, Thư viện đã được Nhà trường đầu tư liên kết để mua quyền truy cập cơ sở dữ liệu (CSDL) trong nước và quốc tế: CSDL Tài liệu Khoa học và Công nghệ Việt Nam, CSDL ProQuest Central, CSDL Springer Link.",16);description.Name="login-introduction";description.ForeColor=ColorTranslator.FromHtml("#526075");
        var left=Ui.Stack(logoRow,welcome,description);left.Gap=24;
        var right=Ui.Card("Đăng nhập",Ui.Stack(Ui.Field("Tên đăng nhập",usernameBox),Ui.Field("Mật khẩu",passwordBox),statusLabel,loginButton,Ui.Note("Vai trò được cấp bởi quản trị; tài khoản độc giả được định danh bằng hồ sơ trường.")));
        var columns=new UiColumns(left,right){FirstFraction=.58f,Gap=44,StackBelow=850,Margin=Padding.Empty};
        var host=new Panel{Dock=DockStyle.Fill,AutoScroll=true};host.Controls.Add(columns);
        void LayoutLogin()
        {
            var inset=UiTheme.Px(host.ClientSize.Width<UiTheme.Px(1100)?32:60);
            columns.SetBounds(inset,UiTheme.Px(48),Math.Max(1,host.ClientSize.Width-2*inset),columns.Height);columns.PerformLayout();
            host.AutoScrollMinSize=new Size(0,columns.Bottom+UiTheme.Px(40));host.PerformLayout();
        }
        var layoutQueued=false;
        host.ClientSizeChanged+=(_,_)=>
        {
            if(!host.IsHandleCreated){LayoutLogin();return;}
            if(layoutQueued)return;layoutQueued=true;
            host.BeginInvoke(()=>{layoutQueued=false;if(!host.IsDisposed)LayoutLogin();});
        };
        Controls.Add(host);AcceptButton=loginButton;
        passwordBox.KeyDown+=async(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await LoginAsync();}};
    }

    private static Label WrappingLabel(string text,float size,bool bold=false)
    {
        var label=Ui.Label(text,size,bold);label.UseCompatibleTextRendering=true;
        label.SizeChanged+=(_,_)=>
        {
            if(label.Width<=0)return;
            var height=label.GetPreferredSize(new Size(label.Width,0)).Height;
            if(label.Height!=height)label.Height=height;
        };
        return label;
    }

    private async Task LoginAsync()
    {
        loginButton.Enabled=false;
        statusLabel.Text = "Đang xác thực…";
        try
        {
            var session = await authenticationService.LoginAsync(usernameBox.Text, passwordBox.Text);
            sessionContext.Set(session);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (System.Net.Sockets.SocketException)
        {
            statusLabel.Text = "Không kết nối được server. Kiểm tra server TCP và cấu hình Host/Port.";
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or InvalidOperationException or IOException or System.Text.Json.JsonException or OperationCanceledException)
        {
            statusLabel.Text = exception is OperationCanceledException ? "Hết thời gian chờ server." : exception.Message;
        }
        finally {if(!IsDisposed)loginButton.Enabled=true;}
    }
}
