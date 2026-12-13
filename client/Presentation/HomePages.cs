using ThuVienDAU.Models;

namespace ThuVienDAU.Presentation;

internal sealed class HomePage : StyledForm
{
    private readonly SessionInfo? session;
    private readonly Action<string> navigate;
    public HomePage(SessionInfo? session,Action<string> navigate){this.session=session;this.navigate=navigate;}
    protected override void ConfigureWorkspace()
    {
        var role=session?.Role??"DOC_GIA";
        var routes=role switch
        {
            "THU_THU"=>new[]{"borrow","return","room"},
            "BIEN_MUC"=>["titles","marc","inventory"],
            "QUAN_LY_THU_VIEN"=>["import","disposal","circulation-report"],
            "QUAN_TRI"=>["provision","backup","audit"],
            _=>["feedback","connection"]
        };
        var descriptions=new Dictionary<string,string>
        {
            {"borrow","Quét thẻ trường, kiểm tra hạn mức và lập phiếu mượn."},
            {"return","Ghi nhận trả tài liệu và xác nhận tình trạng bản sách."},
            {"room","Đăng ký lượt vào phòng đọc và xác nhận hoàn trả khóa."},
            {"titles","Tra cứu, thêm mới và cập nhật hồ sơ đầu tài liệu."},
            {"marc","Biên tập biểu ghi MARC21 và chỉ số phân loại."},
            {"inventory","Lập đợt kiểm kê kho, đối chiếu bản sách và chốt sổ."},
            {"import","Đối chiếu và nhập danh sách độc giả từ tệp CSV/XLSX."},
            {"disposal","Xem xét và phê duyệt đề nghị thanh lý tài liệu."},
            {"circulation-report","Tổng hợp số liệu mượn trả, quá hạn và lượt đọc."},
            {"provision","Tạo tài khoản cán bộ và phân quyền theo vai trò nghiệp vụ."},
            {"backup","Thực hiện sao lưu cơ sở dữ liệu và phục hồi từ bản lưu."},
            {"audit","Tra cứu lịch sử thao tác hệ thống theo thời gian và tài khoản."},
            {"feedback","Gửi phản hồi dịch vụ thư viện hoặc đề xuất bổ sung tài liệu."},
            {"connection","Kiểm tra trạng thái kết nối tới máy chủ và cơ sở dữ liệu."}
        };

        var accountText=session is null?"Chưa đăng nhập":$"{session.DisplayName} ({session.Username})";
        var sessionCard=Ui.Card("Thông tin phiên làm việc",new UiColumns(
            SummaryItem("Tài khoản",accountText),
            SummaryItem("Vai trò",UiText.Display(role)),
            SummaryItem("Ngày làm việc",$"{DateTime.Today:dd/MM/yyyy}"))
        {StackBelow=620});

        var shortcuts=routes.Select((id,index)=>
        {
            var route=WorkspaceRoutes.Get(id);
            var desc=Ui.Label(descriptions[id],13,false,46);
            desc.ForeColor=UiTheme.Muted;
            var open=Ui.Button("Mở chức năng",()=>navigate(id),index==0);
            var body=Ui.Stack(desc,Ui.Actions(open));
            body.Gap=10;
            var card=Ui.Card(route.Title,body);
            card.Cursor=Cursors.Hand;
            card.Click+=(_,_)=>navigate(id);
            desc.Click+=(_,_)=>navigate(id);
            foreach(var heading in UiTheme.Descendants(card).OfType<Label>())heading.Click+=(_,_)=>navigate(id);
            return (Control)card;
        }).ToArray();

        var quickSection=Ui.Stack(SectionTitle("Tác vụ trọng tâm"),new UiColumns(shortcuts){StackBelow=680});
        quickSection.Gap=10;

        var pageStack=Ui.Stack(sessionCard,quickSection);
        pageStack.Gap=14;
        Ui.Page(this,"",pageStack);
    }

    private static Label SectionTitle(string text)
    {
        var label=Ui.Label(text,16,true,26);
        label.ForeColor=UiTheme.Text;
        return label;
    }

    private static Control SummaryItem(string captionText,string valueText)
    {
        var caption=Ui.Label(captionText,11,false,18);
        caption.ForeColor=UiTheme.Muted;
        var value=Ui.Label(valueText,14,true,26);
        value.AutoEllipsis=true;
        var stack=Ui.Stack(caption,value);
        stack.Gap=2;
        return stack;
    }
}
internal sealed class HelpPage : StyledForm
{
    protected override void ConfigureWorkspace()=>Ui.Page(this,"Các bước cơ bản theo công việc. Dùng Tab để chuyển ô và Enter tại ô quét.",Ui.Stack(new UiColumns(Ui.Card("Mượn sách",Ui.Note("1. Quét mã trường, kiểm tra độc giả.\n2. Quét sách, kiểm tra nhan đề/hạn mức.\n3. Lập phiếu, sau đó xem hoặc in phiếu.")),Ui.Card("Trả sách",Ui.Note("1. Tìm sách đang mượn.\n2. Kiểm tra bình thường, hỏng hoặc báo mất.\n3. Ghi nhận trả rồi xử lý vi phạm nếu có."))),new UiColumns(Ui.Card("Nhập tài liệu",Ui.Note("1. Lưu hồ sơ đầu tài liệu.\n2. Đối chiếu DDC23 bản in tiếng Việt rút gọn.\n3. Biên mục, thêm bản sách và chọn dãy/ngăn.")),Ui.Card("Khi có lỗi kết nối",Ui.Note("Giữ thông tin đang nhập.\nNếu chưa rõ kết quả, tra lịch sử trước khi gửi lại.\nLiên hệ quản trị nếu cần kiểm tra cấu hình.")))),Ui.Footer("Không chia sẻ mật khẩu hoặc phiên đăng nhập."));
}
internal sealed class ConnectionPage(Action check) : StyledForm
{
    private readonly Button checkButton=Ui.Button("Kiểm tra kết nối",check,true);
    public void SetBusy(bool value){checkButton.Enabled=!value;UseWaitCursor=value;}
    protected override void ConfigureWorkspace()=>Ui.Page(this,"",Ui.Stack(Ui.Card("Trạng thái hệ thống",Ui.Stack(Ui.Label("Máy trạm → Máy chủ thư viện → Cơ sở dữ liệu",17,true,36),Ui.Actions(checkButton)))),Ui.Footer(""));
}
