using System.Drawing.Drawing2D;
using ThuVienDAU.Models;

namespace ThuVienDAU.Presentation;

public sealed record WorkspaceRoute(string Id,string Title,string Group,string[] Roles);
public static class WorkspaceRoutes
{
    private static readonly string[] All=["THU_THU","BIEN_MUC","QUAN_LY_THU_VIEN","QUAN_TRI","DOC_GIA"],Staff=["THU_THU","BIEN_MUC","QUAN_LY_THU_VIEN","QUAN_TRI"],Desk=["THU_THU","QUAN_LY_THU_VIEN"],Catalog=["BIEN_MUC","QUAN_LY_THU_VIEN"],Admin=["QUAN_TRI","QUAN_LY_THU_VIEN"];
    public static readonly WorkspaceRoute[] AllRoutes=[
        new("home","Trang làm việc","Bắt đầu",All),new("borrow","Mượn sách","Phục vụ bạn đọc",Desk),new("return","Trả sách","Phục vụ bạn đọc",Desk),new("renew","Gia hạn","Phục vụ bạn đọc",Desk),new("history","Lịch sử và in phiếu","Phục vụ bạn đọc",Desk),
        new("violations","Vi phạm và bồi thường","Phục vụ bạn đọc",Desk),new("collection","Thu tiền và biên lai","Phục vụ bạn đọc",Desk),new("room","Phòng đọc","Phục vụ bạn đọc",Desk),
        new("readers","Hồ sơ độc giả","Độc giả",Staff),new("import","Nhập danh sách trường","Độc giả",["QUAN_LY_THU_VIEN"]),new("reader-accounts","Đăng nhập độc giả","Độc giả",["BIEN_MUC"]),
        new("titles","Đầu tài liệu","Tài liệu",Catalog),new("marc","Biên mục thư mục","Tài liệu",Catalog),new("ddc","Phân loại DDC23","Tài liệu",Catalog),new("copies","Bản sách","Tài liệu",Catalog),new("projects","Đồ án và luận văn","Tài liệu",Catalog),
        new("locations","Dãy kệ và ngăn","Kho tài liệu",Catalog),new("labels","In mã vạch và nhãn gáy","Kho tài liệu",Catalog),new("inventory","Kiểm kê","Kho tài liệu",Catalog),new("disposal","Thanh lý","Kho tài liệu",Catalog),
        new("reader-report","Báo cáo độc giả","Báo cáo",Admin),new("stock-report","Báo cáo tài liệu và kho","Báo cáo",Catalog),new("circulation-report","Báo cáo phục vụ bạn đọc","Báo cáo",Desk),new("feedback","Góp ý và đề xuất sách","Trao đổi",["THU_THU","QUAN_LY_THU_VIEN","DOC_GIA"]),
        new("settings","Cấu hình thư viện","Quản trị",Admin),new("audit","Nhật ký thao tác","Quản trị",Admin),new("backup","Sao lưu và phục hồi","Quản trị",Admin),new("provision","Cấp tài khoản","Quản trị",["QUAN_TRI"]),
        new("help","Hướng dẫn sử dụng","Hỗ trợ",All),new("connection","Kiểm tra kết nối","Hỗ trợ",All),new("void-violation","Hủy hiệu lực phiếu vi phạm","Phục vụ bạn đọc",["QUAN_LY_THU_VIEN"])
    ];
    public static bool CanUse(string id,string role)=>AllRoutes.Any(r=>r.Id==id&&r.Roles.Contains(role));
    public static WorkspaceRoute Get(string id)=>AllRoutes.First(r=>r.Id==id);
}

public sealed class UiNavButton : Button
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Active { get;set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Child { get;set; }
    public UiNavButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Height=UiTheme.Px(42);TextAlign=ContentAlignment.MiddleLeft;Cursor=Cursors.Hand;UseVisualStyleBackColor=false;BackColor=Color.White;Font=UiTheme.Font(14);}
    protected override void OnPaint(PaintEventArgs e)
    {
        var hover=ClientRectangle.Contains(PointToClient(Cursor.Position));e.Graphics.Clear(hover?UiTheme.Canvas:Color.White);
        TextRenderer.DrawText(e.Graphics,Child?Text:Text.ToUpperInvariant(),UiTheme.Font(Child?14:13),new Rectangle(UiTheme.Px(Child?32:16),0,Width-UiTheme.Px(Child?43:27),Height),Active?UiTheme.Primary:UiTheme.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
        if(!Child){using var pen=new Pen(UiTheme.Line);e.Graphics.DrawLine(pen,0,Height-1,Width,Height-1);}
        if(Focused)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(4,4,Width-8,Height-8));
    }
}

internal sealed class UiNavGroup : Panel
{
    private readonly Button header;
    private readonly Panel children=new(){BackColor=Color.White};
    private readonly List<UiNavButton> links=[];
    public bool Expanded{get;private set;}
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Current{get;set;}
    public string GroupName{get;}
    public UiNavGroup(string name,IEnumerable<WorkspaceRoute> routes,Action<string> navigate)
    {
        GroupName=name;DoubleBuffered=true;BackColor=Color.White;
        header=new Button{Tag="ui-nav-header",AccessibleName=name,Text=name,Height=46,FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false,Font=UiTheme.Font(14,FontStyle.Bold),TabStop=true};header.FlatAppearance.BorderSize=0;
        header.Paint+=(_,e)=>
        {
            e.Graphics.Clear(Color.White);
            TextRenderer.DrawText(e.Graphics,name.ToUpperInvariant(),UiTheme.Font(13),new Rectangle(UiTheme.Px(16),0,Math.Max(1,header.Width-UiTheme.Px(49)),UiTheme.Px(52)),Current?UiTheme.Primary:UiTheme.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak);
            using var pen=new Pen(Current?UiTheme.Primary:UiTheme.Muted,1.5f);var x=header.Width-UiTheme.Px(22);var y=UiTheme.Px(26);var k=UiTheme.Px(4);Point[] points=Expanded?[new Point(x-k,y+k/2),new Point(x,y-k/2),new Point(x+k,y+k/2)]:[new Point(x-k,y-k/2),new Point(x,y+k/2),new Point(x+k,y-k/2)];e.Graphics.DrawLines(pen,points);
            if(header.Focused)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(3,3,header.Width-6,header.Height-6));
        };
        header.Click+=(_,_)=>SetExpanded(!Expanded);Controls.Add(header);Controls.Add(children);
        foreach(var route in routes){var link=new UiNavButton{Child=true,Text=route.Title,Tag=route.Id,AccessibleName=route.Title};link.Click+=(_,_)=>navigate(route.Id);links.Add(link);children.Controls.Add(link);}

    }
    public void SetExpanded(bool value){Expanded=value;children.Visible=value;header.AccessibleDescription=value?"Nhóm đang mở, nhấn Enter để thu gọn":"Nhóm đang thu gọn, nhấn Enter để mở";PerformLayout();Parent?.PerformLayout();header.Invalidate();}
    public UiNavButton? SelectedLink=>links.FirstOrDefault(link=>link.Active);
    public void SelectRoute(string id){foreach(var link in links){link.Active=Equals(link.Tag,id);link.Invalidate();}header.Invalidate();Invalidate();}
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);if(header is null)return;
        header.SetBounds(0,0,Width,UiTheme.Px(52));children.SetBounds(0,UiTheme.Px(52),Width,UiTheme.Px(links.Count*46+12));
        for(int i=0;i<links.Count;i++)links[i].SetBounds(0,UiTheme.Px(4+i*46),children.Width,UiTheme.Px(46));
        var height=Expanded?children.Bottom+1:UiTheme.Px(52)+1;if(Height!=height)Height=height;
    }
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);using var pen=new Pen(UiTheme.Line);e.Graphics.DrawLine(pen,0,Height-1,Width,Height-1);}

}

public sealed class UiShell : UserControl
{
    private readonly Panel sidebar=new(){Dock=DockStyle.Left,Width=UiTheme.Px(256),BackColor=Color.White};
    private readonly Panel navigation=new(){Dock=DockStyle.Fill,AutoScroll=true,Padding=Padding.Empty,BackColor=Color.White,Name="Navigation"};
    private readonly Panel content=new(){Dock=DockStyle.Fill,Padding=new Padding(UiTheme.Px(25),UiTheme.Px(22),UiTheme.Px(25),0),BackColor=UiTheme.Canvas,Name="WorkspaceHost"};
    private readonly Label title=Ui.Label("Trang làm việc",24,true,32),breadcrumb=Ui.Label("BẮT ĐẦU",11,false,16),user=Ui.Label("",12,true),role=Ui.Label("",11),connection=Ui.Label("Chưa kiểm tra",12),status=Ui.Label("Sẵn sàng",12),date=Ui.Label("",11);
    private readonly Button logout=Ui.Button("Đăng xuất",()=>{});
    private readonly Label avatar=Ui.Label("CB",12,true);
    private readonly Panel header=new(){Dock=DockStyle.Top,Height=UiTheme.Px(82),BackColor=Color.White};
    private readonly List<UiNavGroup> groups=[];
    private UiNavButton home=null!;
    private SessionInfo? session;
    private readonly Dictionary<string,Form> pages=[];
    private string active="home";
    public event Action<string>? NavigationRequested;
    public event Action? LogoutRequested;
    public event Action<Form>? PageCreated;
    public Control ClientSurface=>this;
    public string CurrentRoute=>active;
    public Form? ActivePage=>pages.TryGetValue(active,out var page)?page:null;
    public UiShell()
    {
        Font=UiTheme.Font();Dock=DockStyle.Fill;BackColor=UiTheme.Canvas;DoubleBuffered=true;
        var brand=new Panel{Dock=DockStyle.Top,Height=UiTheme.Px(104),BackColor=Color.White};
        var logo=new PictureBox{Image=UiTheme.Logo,SizeMode=PictureBoxSizeMode.Zoom,Location=new Point(UiTheme.Px(12),UiTheme.Px(28)),Size=UiTheme.Size(48,48),AccessibleName="Logo Đại học Kiến trúc Đà Nẵng"};
        var name=Ui.Label("Thư viện DAU",17,true);name.ForeColor=UiTheme.Primary;name.Bounds=UiTheme.Rect(70,29,170,27);
        var school=Ui.Label("Đại học Kiến trúc Đà Nẵng",10);school.Bounds=UiTheme.Rect(70,57,176,20);school.ForeColor=UiTheme.Muted;
        brand.Controls.AddRange([logo,name,school]);brand.Paint+=(_,e)=>e.Graphics.DrawLine(Pens.Gainsboro,0,UiTheme.Px(103),brand.Width,UiTheme.Px(103));
        var help=new Panel{Dock=DockStyle.Bottom,Height=UiTheme.Px(83),BackColor=Color.White};var helpButton=Ui.Button("Hướng dẫn sử dụng",()=>NavigationRequested?.Invoke("help"));helpButton.Bounds=UiTheme.Rect(10,9,230,37);helpButton.Tag="ui-link";var note=Ui.Label("Dùng thẻ trường để định danh.",11);note.ForeColor=UiTheme.Muted;note.Bounds=UiTheme.Rect(20,51,226,20);help.Controls.AddRange([helpButton,note]);
        sidebar.Controls.Add(navigation);sidebar.Controls.Add(help);sidebar.Controls.Add(brand);
        var main=new Panel{Dock=DockStyle.Fill,BackColor=UiTheme.Canvas};var footer=new Panel{Dock=DockStyle.Bottom,Height=UiTheme.Px(29),BackColor=Color.White};footer.Controls.AddRange([status,date]);status.ForeColor=role.ForeColor=breadcrumb.ForeColor=UiTheme.Muted;date.ForeColor=UiTheme.Muted;
        footer.Resize+=(_,_)=>{status.SetBounds(UiTheme.Px(21),UiTheme.Px(2),Math.Max(0,footer.Width-UiTheme.Px(260)),UiTheme.Px(25));date.SetBounds(Math.Max(0,footer.Width-UiTheme.Px(230)),UiTheme.Px(2),UiTheme.Px(210),UiTheme.Px(25));};date.Text=DateTime.Now.ToString("dd/MM/yyyy");date.TextAlign=ContentAlignment.MiddleRight;
        user.AutoEllipsis=role.AutoEllipsis=true;
        header.Controls.AddRange([breadcrumb,title,connection,avatar,user,role,logout]);logout.Click+=(_,_)=>LogoutRequested?.Invoke();avatar.BackColor=UiTheme.Tint;avatar.ForeColor=UiTheme.Primary;avatar.TextAlign=ContentAlignment.MiddleCenter;
        header.Resize+=(_,_)=>LayoutHeader();header.Paint+=(_,e)=>e.Graphics.DrawLine(Pens.Gainsboro,0,header.Height-1,header.Width,header.Height-1);
        main.Controls.Add(content);main.Controls.Add(header);main.Controls.Add(footer);Controls.Add(main);Controls.Add(sidebar);
        navigation.Resize+=(_,_)=>LayoutNavigation();Resize+=(_,_)=>{sidebar.Width=Width<=UiTheme.Px(1150)?UiTheme.Px(224):UiTheme.Px(256);helpButton.Width=sidebar.Width-UiTheme.Px(20);LayoutNavigation();};
    }
    public void SetSession(SessionInfo? value)
    {
        session=value;user.Text=value?.DisplayName??"Chưa đăng nhập";role.Text=value is null?"":UiText.Display(value.Role);
        avatar.Text=value is null?"CB":string.Concat(value.DisplayName.Split(' ',StringSplitOptions.RemoveEmptyEntries).TakeLast(2).Select(x=>x[0])).ToUpperInvariant();
        foreach(var page in pages.Values)page.Dispose();pages.Clear();foreach(Control old in navigation.Controls.Cast<Control>().ToArray())old.Dispose();navigation.Controls.Clear();groups.Clear();
        home=new UiNavButton{Text="Trang làm việc",Tag="home",Active=true};home.Click+=(_,_)=>NavigationRequested?.Invoke("home");navigation.Controls.Add(home);
        if(value is not null)foreach(var name in new[]{"Phục vụ bạn đọc","Độc giả","Tài liệu","Kho tài liệu","Báo cáo","Trao đổi","Quản trị"})
        {
            var routes=WorkspaceRoutes.AllRoutes.Where(x=>x.Group==name&&x.Roles.Contains(value.Role)&&x.Id!="void-violation").ToArray();if(routes.Length==0)continue;
            var group=new UiNavGroup(name,routes,id=>NavigationRequested?.Invoke(id));groups.Add(group);navigation.Controls.Add(group);group.SizeChanged+=(_,_)=>LayoutNavigation();
        }
        LayoutNavigation();LayoutHeader();
    }
    private void LayoutHeader()
    {
        breadcrumb.SetBounds(UiTheme.Px(25),UiTheme.Px(15),Math.Max(UiTheme.Px(80),header.Width-UiTheme.Px(460)),UiTheme.Px(16));title.SetBounds(UiTheme.Px(25),UiTheme.Px(34),Math.Max(UiTheme.Px(80),header.Width-UiTheme.Px(460)),UiTheme.Px(35));
        logout.SetBounds(Math.Max(0,header.Width-UiTheme.Px(108)),UiTheme.Px(20),UiTheme.Px(83),UiTheme.Px(40));role.SetBounds(header.Width-UiTheme.Px(244),UiTheme.Px(43),UiTheme.Px(128),UiTheme.Px(20));user.SetBounds(header.Width-UiTheme.Px(244),UiTheme.Px(22),UiTheme.Px(128),UiTheme.Px(20));avatar.SetBounds(header.Width-UiTheme.Px(287),UiTheme.Px(24),UiTheme.Px(34),UiTheme.Px(34));connection.SetBounds(header.Width-UiTheme.Px(421),UiTheme.Px(23),UiTheme.Px(128),UiTheme.Px(35));connection.ForeColor=UiTheme.Muted;
    }
    private void LayoutNavigation()
    {
        if(home is null)return;navigation.SuspendLayout();var width=Math.Max(0,navigation.ClientSize.Width);
        var y=navigation.AutoScrollPosition.Y;home.SetBounds(0,y,width,UiTheme.Px(52));y+=UiTheme.Px(52);
        foreach(var group in groups){group.SetBounds(0,y,width,group.Height);group.PerformLayout();y+=group.Height;}
        navigation.AutoScrollMinSize=new Size(0,y-navigation.AutoScrollPosition.Y+UiTheme.Px(12));navigation.ResumeLayout();
    }
    public void ShowPage(string id,Func<Form> create)
    {
        var meta=WorkspaceRoutes.Get(id);if(session is null&&id is not ("home" or "help" or "connection"))return;
        if(session is not null&&!WorkspaceRoutes.CanUse(id,session.Role))return;
        if(!pages.TryGetValue(id,out var next))
        {
            next=create();next.TopLevel=false;next.FormBorderStyle=FormBorderStyle.None;next.MinimumSize=Size.Empty;next.Dock=DockStyle.Fill;
            if(next is StyledForm styled)styled.WorkspaceRoute=id;PageCreated?.Invoke(next);pages.Add(id,next);content.Controls.Add(next);
        }
        foreach(var page in pages.Values)if(page!=next)page.Hide();
        active=id;next.Show();next.BringToFront();title.Text=meta.Title;breadcrumb.Text=meta.Group.ToUpperInvariant();home.Active=id=="home";home.Invalidate();
        foreach(var group in groups){group.Current=group.GroupName==meta.Group;group.SelectRoute(id=="void-violation"?"violations":id);if(group.Current)group.SetExpanded(true);}
        LayoutNavigation();
        if(id=="home")navigation.AutoScrollPosition=Point.Empty;
        else if(groups.FirstOrDefault(group=>group.Current)?.SelectedLink is { } selected)navigation.ScrollControlIntoView(selected);
    }
    public void SetConnectionBusy(bool value){if(pages.TryGetValue("connection",out var page)&&page is ConnectionPage connectionPage)connectionPage.SetBusy(value);}
    public void SetStatus(string message){status.Text=message;status.AccessibleName=message;}
    public void SetConnection(bool? connected){connection.Text=connected is null?"Chưa kiểm tra":connected.Value?"● Đã kết nối":"Cần kiểm tra";connection.ForeColor=connected==true?UiTheme.Success:UiTheme.Warning;}
    protected override void Dispose(bool disposing){if(disposing)foreach(var page in pages.Values)page.Dispose();base.Dispose(disposing);}
}
