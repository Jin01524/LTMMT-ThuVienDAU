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
        var routes=role switch{"THU_THU"=>new[]{"borrow","return","room"},"BIEN_MUC"=>["titles","marc","inventory"],"QUAN_LY_THU_VIEN"=>["import","disposal","circulation-report"],"QUAN_TRI"=>["provision","backup","audit"],_=>["feedback","help"]};
        var heading=Ui.Label("Chào bạn, bắt đầu từ đâu?",28,true,42);
        var date=Ui.Label($"{DateTime.Today:dddd · dd/MM/yyyy}",12,false,35);date.TextAlign=ContentAlignment.MiddleRight;
        var welcome=Ui.Stack(Ui.Label("MỘT NGÀY LÀM VIỆC RÕ RÀNG",11),new UiColumns(heading,date){FirstFraction=.74f},Ui.Label("Các công việc phù hợp với vai trò "+UiText.Display(role).ToLowerInvariant()+".",14));welcome.Gap=4;
        var descriptions=new Dictionary<string,string>{{"borrow","Định danh thẻ trường, quét sách và lập phiếu."},{"return","Ghi nhận sách trả và kiểm tra tình trạng."},{"room","Nhận thẻ, giao chìa khóa và xác nhận lượt ra."},{"titles","Tìm nhan đề hoặc bổ sung hồ sơ tài liệu."},{"marc","Nhập thông tin thư mục và kiểm tra biểu ghi."},{"inventory","Lập đợt, bắt đầu kiểm, đối chiếu rồi chốt."},{"import","Kiểm tra danh sách trường trước khi nhập."},{"disposal","Xem các đề nghị đang chờ xét duyệt."},{"circulation-report","Xem dữ liệu và xuất báo cáo theo thời gian."},{"provision","Cấp vai trò và đăng nhập theo quyền quản trị."},{"backup","Lưu bản sao và phục hồi có xác nhận."},{"audit","Tra lại người thực hiện và nội dung thay đổi."},{"feedback","Gửi góp ý hoặc đề xuất bổ sung tài liệu."},{"help","Xem hướng dẫn từng bước."}};
        var shortcuts=routes.Select(id=>
        {
            var card=Ui.Card(WorkspaceRoutes.Get(id).Title,Ui.Label(descriptions[id],13,false,50));card.Cursor=Cursors.Hand;card.Click+=(_,_)=>navigate(id);foreach(var child in UiTheme.Descendants(card))child.Click+=(_,_)=>navigate(id);return (Control)card;
        }).ToArray();
        var attention=Ui.Card("Việc cần chú ý",Ui.Stack(Ui.Label("Kiểm tra đúng hồ sơ và điều kiện trước khi lưu",14,true),Ui.Label("Số liệu và điều kiện nghiệp vụ được lấy từ máy chủ trong từng chức năng.",12),Ui.Actions(Ui.Button("Hướng dẫn sử dụng",()=>navigate("help")))));
        Ui.Page(this,"",Ui.Stack(welcome,new UiColumns(shortcuts),attention,Ui.Note("Lịch phục vụ: thứ Hai–thứ Sáu 07:30–11:30, 13:30–17:00; thứ Bảy 07:30–11:30. Ngừng làm thủ tục mượn 15 phút trước khi kết thúc mỗi buổi.")),Ui.Footer("Chọn một công việc để bắt đầu."));
    }
}
internal sealed class HelpPage : StyledForm
{
    protected override void ConfigureWorkspace()=>Ui.Page(this,"Các bước cơ bản theo công việc. Dùng Tab để chuyển ô và Enter tại ô quét.",Ui.Stack(new UiColumns(Ui.Card("Mượn sách",Ui.Note("1. Quét mã trường, kiểm tra độc giả.\n2. Quét sách, kiểm tra nhan đề/hạn mức.\n3. Lập phiếu, sau đó xem hoặc in phiếu.")),Ui.Card("Trả sách",Ui.Note("1. Tìm sách đang mượn.\n2. Kiểm tra bình thường, hỏng hoặc báo mất.\n3. Ghi nhận trả rồi xử lý vi phạm nếu có."))),new UiColumns(Ui.Card("Nhập tài liệu",Ui.Note("1. Lưu hồ sơ đầu tài liệu.\n2. Đối chiếu DDC23 bản in tiếng Việt rút gọn.\n3. Biên mục, thêm bản sách và chọn dãy/ngăn.")),Ui.Card("Khi có lỗi kết nối",Ui.Note("Giữ thông tin đang nhập.\nNếu chưa rõ kết quả, tra lịch sử trước khi gửi lại.\nLiên hệ quản trị nếu cần kiểm tra cấu hình.")))),Ui.Footer("Không chia sẻ mật khẩu hoặc phiên đăng nhập."));
}
internal sealed class ConnectionPage(Action check) : StyledForm
{
    private readonly Button checkButton=Ui.Button("Kiểm tra kết nối",check,true);
    public void SetBusy(bool value){checkButton.Enabled=!value;}
    protected override void ConfigureWorkspace()=>Ui.Page(this,"Kiểm tra kết nối tới máy chủ thư viện và cơ sở dữ liệu.",Ui.Stack(Ui.Card("Trạng thái hệ thống",Ui.Stack(Ui.Label("Máy trạm → Máy chủ thư viện → Cơ sở dữ liệu",17,true,36),Ui.Note("Bấm kiểm tra để gửi yêu cầu thực tế. Kết quả hiện ở thanh trạng thái và hộp thông báo."),Ui.Actions(checkButton))),Ui.Note("Khi chưa xác nhận kết quả một giao dịch, tra lịch sử trước khi lập lại phiếu.","warn")),Ui.Footer("Thông tin máy chủ được quản trị cấu hình trên máy trạm."));
}
