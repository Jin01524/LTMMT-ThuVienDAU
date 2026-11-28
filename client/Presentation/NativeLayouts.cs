using ThuVienDAU.Catalog;
using ThuVienDAU.Circulation.LT01;

namespace ThuVienDAU.Presentation;

// Reuse each module's existing controls and event handlers. Only layout and presentation change here.
public static partial class NativeLayouts
{
    public static void Configure(StyledForm form,string route,Dictionary<string,Control> bindings)
    {
        var p=new PageParts(form,bindings);
        switch(route)
        {
            case "borrow":Borrow(p,(BorrowForm)form);break;
            case "return":Return(p);break;
            case "renew":Renew(p);break;
            case "history":History(p);break;
            case "collection":Collection(p);break;
            case "violations":Violations(p);break;
            case "void-violation":VoidViolation(p);break;
            case "room":Room(p);break;
            case "feedback":Feedback(p);break;
            case "circulation-report":CirculationReport(p);break;
            case "readers":Readers(p);break;
            case "reader-accounts":ReaderAccounts(p);break;
            case "provision":Provision(p);break;
            case "import":Import(p);break;
            case "reader-report":ReaderReport(p);break;
            case "settings":Administration(p);break;
            case "backup":Backup(p);break;
            case "catalog-list":CatalogList(p);break;
            case "marc":Marc(p,(MarcForm)form);break;
            case "projects":Projects(p);break;
            case "inventory":Inventory(p,(StocktakeForm)form);break;
            case "disposal":Disposal(p);break;
            case "stock-report":StockReport(p);break;
            case "labels":Labels(p);break;
            default:throw new InvalidOperationException("Chưa có bố cục: "+route);
        }
    }
    public static void Navigate(Control from,string route)
    {
        for(Control? parent=from;parent is not null;parent=parent.Parent)
            if(parent is Forms.MainForm main){main.Navigate(route);return;}
    }
    private static void Borrow(PageParts p,BorrowForm form)
    {
        Button find=p.Button("_btnFindReader","Tìm độc giả"),add=p.Button("_btnAddCopy","Thêm vào phiếu");
        Button submit=p.Button("_btnSubmit","Lập phiếu mượn",true),reset=p.Button("_btnReset","Làm phiếu mới");
        var identity=Ui.Stack(new UiInputRow(p.Field("_txtReaderCode","Mã sinh viên / mã cán bộ"),find),new BorrowIdentity(form,p.Get<Label>("_lblReaderInfo")));
        var left=Ui.Stack(Ui.Card("Tìm độc giả",identity,1),Ui.Note("Sinh viên: tối đa 2 nhan đề / 10 ngày.\nCán bộ: tối đa 3 nhan đề / 15 ngày.\nKhông mượn hai bản cùng nhan đề."));
        Label selected=Ui.Label("Chưa chọn độc giả",15,true),due=Ui.Label("Chọn độc giả trước",16,true);
        void UpdateSummary(){var r=form.UiReader;selected.Text=r is null?"Chưa chọn độc giả":$"Đã chọn {form.UiCartCount} / {Math.Max(0,r.MaxBorrowLimit-r.ActiveBorrowCount)} nhan đề có thể mượn";due.Text=r is null?"Chọn độc giả trước":$"Hạn trả dự kiến: {DateTime.Today.AddDays(r.LoanDays):dd/MM/yyyy}";}
        var grid=p.Get<DataGridView>("_grid");grid.RowsAdded+=(_,_)=>UpdateSummary();grid.RowsRemoved+=(_,_)=>UpdateSummary();p.Get<Label>("_lblReaderInfo").TextChanged+=(_,_)=>UpdateSummary();
        UpdateSummary();
        p.Button("_btnRemoveCopy","Bỏ dòng đang chọn");
        grid.Columns["RegNo"]!.Visible=false;grid.Columns["Condition"]!.Visible=false;grid.Columns["Barcode"]!.HeaderText="Mã vạch / ĐKCB";
        grid.Columns.Add(new DataGridViewLinkColumn{Name="UiRemove",HeaderText="Thao tác",Text="Bỏ khỏi phiếu",UseColumnTextForLinkValue=true,LinkColor=UiTheme.Primary,ActiveLinkColor=UiTheme.Primary,TrackVisitedState=false});
        grid.CellContentClick+=(_,e)=>{if(e.RowIndex>=0&&grid.Columns[e.ColumnIndex].Name=="UiRemove")form.UiRemoveCopy(e.RowIndex);};
        grid.CellFormatting+=(_,e)=>{if(e.RowIndex>=0&&grid.Columns[e.ColumnIndex].Name=="Barcode")e.Value=grid.Rows[e.RowIndex].Cells["Barcode"].Value+"\n"+grid.Rows[e.RowIndex].Cells["RegNo"].Value;};grid.Columns["Barcode"]!.DefaultCellStyle.WrapMode=DataGridViewTriState.True;
        var right=Ui.Stack(Ui.Card("Thêm sách vào phiếu",Ui.Stack(new UiInputRow(p.Field("_txtBarcode","Mã vạch / số đăng ký cá biệt"),add),p.Grid("_grid",210)),2),Ui.Card("Kiểm tra phiếu mượn",Ui.Stack(selected,due,Ui.Note("Hạn trả chính thức và điều kiện mượn do máy chủ kiểm tra khi lập phiếu.")),3));
        p.Page("Định danh bằng thẻ trường, thêm từng bản sách rồi kiểm tra trước khi lập phiếu.",new UiColumns(left,right){FirstFraction=.36f,StackBelow=850},"Kiểm tra độc giả và từng nhan đề trước khi xác nhận.",reset,submit);
    }
    private static void Return(PageParts p)
    {
        var scan=p.Button("_btnScan","Tìm và thêm sách trả");
        var fields=Ui.Stack(new UiColumns(p.Field("_txtBarcode","Mã vạch / số đăng ký cá biệt"),p.Field("_cboOutcome","Kết quả trả")),p.Field("_txtNote","Ghi chú tình trạng"),Ui.Actions(scan,p.Button("_btnRemove","Bỏ khỏi danh sách")));
        p.Page("Quét từng bản đang mượn, chọn kết quả thực tế rồi thêm vào danh sách trả. Có thể trả một phần phiếu.",Ui.Stack(Ui.Card("Tìm bản sách và kết quả trả",fields,1),Ui.Card("Danh sách chờ ghi nhận",Ui.Stack(p.Grid("_grid",280),p.Text("_lblSummary",46)),2),Ui.Note("Báo mất được ghi nhận trong luồng trả. Lập phiếu quá hạn hoặc bồi thường ở bước Vi phạm; không tự thu tiền khi nhận trả.","warn")),"Gửi một lần cho các bản đã kiểm tra.",p.Button("_btnReset","Làm danh sách mới"),p.Button("_btnSubmit","Ghi nhận danh sách trả",true));
    }
    private static void Renew(PageParts p)=>p.Page("Chọn khoản mượn, kiểm tra điều kiện và nhập hạn trả mới theo nội quy. Không áp số lần/ngày gia hạn cố định.",Ui.Stack(Ui.Card("Các khoản mượn đang mở",Ui.Stack(p.Field("keyword","Mã độc giả / mã vạch"),p.Actions("Tải khoản mượn"),p.Grid("grid",270))),Ui.Card("Hạn trả mới và căn cứ",Ui.Stack(new UiColumns(p.Field("newDue","Hạn trả mới *"),p.Field("reason","Căn cứ gia hạn *")),p.Text("confirmed",42),Ui.Note("Đây là xác nhận nghiệp vụ tại quầy. Máy chủ kiểm tra lại quyền mượn, nợ phạt, quá hạn và ngày mới.","warn")))),"Kiểm tra điều kiện trước khi xác nhận.",p.Button("save","Xác nhận gia hạn",true));
    private static void History(PageParts p)
    {
        var kind=p.Original.OfType<ComboBox>().First(x=>!ReferenceEquals(x,p.Get<Control>("_cboStatus")));
        var id=p.Original.OfType<NumericUpDown>().First();
        p.Page("Tra lại phiếu trước khi gửi lại một thao tác chưa rõ kết quả. In lại từ chứng từ đã tồn tại.",Ui.Stack(new UiColumns(p.Field("_txtKeyword","Mã độc giả / số phiếu / mã vạch"),p.Field("_cboStatus","Trạng thái")),new UiColumns(p.Field("_dtFrom","Từ ngày mượn"),p.Field("_dtTo","Đến ngày mượn")),p.Text("_chkDate",30),Ui.Actions(p.Button("_btnSearch","Tìm lịch sử",true)),Ui.Card("Các khoản mượn",Ui.Stack(p.Grid("_grid",330),p.Text("_lblStats",35))),Ui.Card("In lại chứng từ",Ui.Stack(new UiColumns(Ui.Field("Loại chứng từ",kind),Ui.Field("Số phiếu",id)),p.Actions("Xem / In lại")))),"Chỉ in lại phiếu đã tồn tại; không lập phiếu trùng.");
    }
    private static void Collection(PageParts p)
    {
        var left=Ui.Card("Khoản chưa thanh toán",Ui.Stack(p.Field("_txtKeyword","Mã độc giả / họ tên"),Ui.Actions(p.Button("_btnSearch","Tải khoản chưa thu")),p.Grid("_grid",340)));
        var right=Ui.Card("Xác nhận thu tiền",Ui.Stack(p.Field("_cboMethod","Hình thức đã nhận"),p.Field("_txtNote","Ghi chú / tham chiếu thu"),Ui.Note("Chuyển khoản chỉ ghi nhận tiền đã được đối chiếu; không có cổng thanh toán trực tuyến."),p.Text("_lblTotal",70),Ui.Note("Chọn nhiều khoản chưa thu của cùng một độc giả; thu đủ tổng các phiếu đã chọn.","warn")));
        p.Page("Chọn khoản cần thu, kiểm tra số tiền rồi xác nhận một lần. Chỉ in biên lai sau khi thu thành công.",new UiColumns(left,right){FirstFraction=.6f,StackBelow=850},"Không tự mở quyền mượn sau khi thu tiền.",p.Button("_btnCollect","Xác nhận đã thu tiền",true));
    }
    private static void Violations(PageParts p)
    {
        var list=Ui.Card("Căn cứ vi phạm",Ui.Stack(p.Field("keyword","Mã độc giả / mã vạch"),p.Actions("Tải căn cứ vi phạm"),p.Grid("grid",280)));
        var fields=Ui.Card("Bồi thường và căn cứ xử lý",Ui.Stack(new UiColumns(p.Field("method","Mất sách: hình thức bồi thường"),p.Field("price","Giá tương đương do Quản lý xác định")),new UiColumns(p.Field("amount","Chi phí hỏng trang do Quản lý xác định"),p.Field("basis","Căn cứ quyết định *")),Ui.Note("Sinh viên quá hạn: 2.000 đồng/ngày/cuốn, loại ngày lễ/Tết đã xác nhận. Cán bộ quá hạn: thông báo đơn vị. Giá và ngày tính phạt do server kiểm lại.","warn")));
        var view=Ui.Button("Xem phiếu / hủy hiệu lực",()=>Navigate(p.Form,"void-violation"));
        var buttons=new List<Button>{p.Button("save","Lập vi phạm / thông báo",true)};
        if(p.Role=="QUAN_LY_THU_VIEN")buttons.Insert(0,view);
        p.Page("Kiểm tra căn cứ tính phạt và bồi thường. Phiếu và chứng từ được lưu lịch sử.",Ui.Stack(list,fields),"Quản lý được hủy hiệu lực phiếu; giữ nguyên biên lai nếu đã thu.",buttons.ToArray());
    }
    private static void VoidViolation(PageParts p)
    {
        var danger=p.Button("_btnVoid","Hủy hiệu lực phiếu");UiTheme.DangerButton(danger);
        p.Page("Chỉ Quản lý được hủy hiệu lực phiếu. Kể cả phiếu đã thu tiền, biên lai vẫn được giữ và không tự hoàn tiền.",Ui.Stack(Ui.Card("Phiếu vi phạm",Ui.Stack(p.Field("_txtKeyword","Mã độc giả / số phiếu"),p.Text("_chkShowVoided",32),Ui.Actions(p.Button("_btnSearch","Tìm phiếu")),p.Grid("_grid",330))),Ui.Card("Căn cứ hủy hiệu lực",p.Field("_txtReason","Lý do hủy *")),Ui.Note("Không xóa chứng từ, không tự mở quyền mượn sau khi hủy phiếu.","warn")),"Kiểm tra đúng phiếu và ghi rõ lý do.",danger);
    }
    private static void Room(PageParts p)=>p.Page("Khi vào: nhận thẻ trường và giao chìa khóa. Khi ra: nhận lại chìa khóa và trả thẻ cho bạn đọc.",Ui.Stack(Ui.Card("Ghi nhận lượt vào / ra",Ui.Stack(new UiColumns(p.Field("_txtCardCode","Mã sinh viên / mã cán bộ"),p.Field("_txtLocker","Số chìa khóa tủ")),p.Field("_txtNote","Ghi chú bàn giao"),Ui.Actions(p.Button("_btnScan","Ghi nhận vào / ra",true)))),Ui.Card("Bạn đọc trong phòng",Ui.Stack(p.Text("_chkOnlyInside",32),Ui.Actions(p.Button("_btnRefresh","Tải danh sách")),p.Grid("_grid",300))),Ui.Note("Mỗi lần lấy tối đa 2 cuốn trong phòng đọc; bạn đọc tự xếp lại sách đúng vị trí. Không tạo phiếu mượn về nhà cho đọc tại chỗ.")),"Xác nhận bàn giao đúng thẻ và chìa khóa ở mỗi lượt.");
    private static void Feedback(PageParts p)
    {
        p.Get<TextBox>("_txtContent").Multiline=true;p.Get<TextBox>("_txtReply").Multiline=true;
        var send=Ui.Card("Gửi phản hồi",Ui.Stack(new UiColumns(p.Field("_txtReaderCode","Mã trường người gửi *"),p.Field("_cboType","Loại nội dung")),new UiColumns(p.Field("_txtSubject","Tiêu đề *"),p.Field("_numTitleId","Mã đầu tài liệu (0: không gắn)")),p.Field("_numRating","Điểm đánh giá (1–5)"),p.Field("_txtContent","Nội dung *",100),Ui.Actions(p.Button("_btnSubmit","Gửi phản hồi",true))));
        var list=Ui.Card(p.Role=="DOC_GIA"?"Phản hồi của tôi":"Danh sách phản hồi",Ui.Stack(new UiColumns(p.Field("_txtSearch","Tìm mã / tên / tiêu đề"),p.Field("_cboFilterType","Loại")),p.Field("_cboFilterStatus","Trạng thái"),Ui.Actions(p.Button("_btnLoad","Tìm phản hồi")),p.Grid("_grid",280)));
        var children=new List<Control>{send,list};
        var process=p.Button("_btnProcess","Đánh dấu đã xử lý",true);
        if(p.Role!="DOC_GIA")children.Add(Ui.Card("Xử lý phản hồi",Ui.Stack(p.Field("_cboProcessStatus","Trạng thái xử lý"),p.Field("_txtReply","Nội dung phản hồi *",95),Ui.Actions(process))));
        p.Page("Gửi góp ý, đề xuất tài liệu hoặc đánh giá đầu tài liệu. Độc giả chỉ xem nội dung của tài khoản mình.",Ui.Stack(children.ToArray()),"Đánh giá cần có đầu tài liệu và điểm từ 1 đến 5.");
    }
    private static void CirculationReport(PageParts p)=>p.Page("Xem số liệu mượn, trả, quá hạn, khoản thu và phòng đọc theo kỳ.",Ui.Stack(new UiColumns(p.Field("_dtFrom","Từ ngày"),p.Field("_dtTo","Đến ngày")),Ui.Actions(p.Button("_btnLoad","Xem báo cáo",true)),new UiColumns(Ui.Card("Lưu thông",p.Text("_lblCardCirculation",160)),Ui.Card("Quá hạn / phòng đọc",p.Text("_lblCardOverdueRoom",160)),Ui.Card("Khoản thu",p.Text("_lblCardFinance",160))),Ui.Card("Chi tiết theo ngày",p.Grid("_grid",300))),"Phân biệt tiền phạt phát sinh và thực thu theo biên lai.");
    private static void Readers(PageParts p)
    {
        var children=new List<Control>{p.Field("searchBox","Tìm mã trường hoặc họ tên"),p.Actions("Tra cứu"),Ui.Card("Danh sách độc giả",p.Grid("grid",340)),Ui.Note("Hồ sơ cập nhật từ danh sách trường. Không xóa hồ sơ hoặc phát hành thẻ thư viện. Khóa đăng nhập độc lập với khóa quyền mượn.")};
        if(p.Role=="QUAN_LY_THU_VIEN")children.Add(Ui.Card("Quyền mượn",Ui.Stack(p.Field("reasonBox","Lý do thay đổi *"),Ui.Actions(p.Button("blockButton","Khóa quyền mượn"),p.Button("unblockButton","Mở quyền mượn")))));
        p.Page("Hồ sơ lấy từ danh sách trường. Xem trạng thái hồ sơ, đối tượng và quyền mượn của độc giả.",Ui.Stack(children.ToArray()),"Chỉ Quản lý được khóa/mở quyền mượn.");
    }
    private static void ReaderAccounts(PageParts p)
    {
        var reason=p.Original.OfType<TextBox>().Single();Button lockButton=p.Take("Khóa tài khoản","Khóa đăng nhập"),unlock=p.Take("Mở tài khoản","Mở đăng nhập");
        p.Page("Chỉ Biên mục được khóa hoặc mở đăng nhập độc giả. Quyền mượn không thay đổi theo thao tác này.",Ui.Stack(Ui.Card("Tài khoản độc giả",p.Grid("grid",330)),Ui.Card("Thay đổi đăng nhập",Ui.Stack(Ui.Field("Lý do *",reason),Ui.Actions(lockButton,unlock))),Ui.Note("Nếu cần đình chỉ mượn, chuyển Quản lý thư viện xử lý quyền mượn.")),"Định danh độc giả bằng thẻ trường; không tạo thêm thẻ thư viện.");
    }
    private static void Provision(PageParts p)
    {
        var roles=p.Get<ComboBox>("roleBox");var reader=p.Get<NumericUpDown>("readerIdBox");var profile=new TextBox{ReadOnly=true,PlaceholderText="Chọn mã trường / họ tên"};
        var choose=Ui.Button("Chọn độc giả",()=>{if(p.Form.TopLevelControl is not Forms.MainForm main||main.CurrentSession is null)return;using var picker=new ReaderPicker(main.CurrentSession.SessionId);if(picker.ShowDialog(p.Form)==DialogResult.OK&&picker.Selection is { } selected){reader.Value=selected.ReaderId;profile.Text=selected.SchoolId+" · "+selected.Name;}});
        void RoleChanged(){reader.Enabled=roles.SelectedItem?.ToString()=="DOC_GIA";choose.Enabled=profile.Enabled=reader.Enabled;}
        roles.SelectedIndexChanged+=(_,_)=>RoleChanged();reader.ValueChanged+=(_,_)=>{if(reader.Value==0)profile.Clear();};RoleChanged();
        p.Page("Quản trị cấp tài khoản và vai trò. Tài khoản Độc giả phải gắn hồ sơ trường đã nhập.",Ui.Stack(Ui.Card("Cấp tài khoản",Ui.Stack(new UiColumns(p.Field("usernameBox","Tên đăng nhập *"),p.Field("roleBox","Vai trò *")),new UiInputRow(Ui.Field("Hồ sơ trường (bắt buộc với Độc giả)",profile),choose),new UiColumns(p.Field("passwordBox","Mật khẩu ban đầu *"),p.Field("confirmPasswordBox","Nhập lại mật khẩu *")),Ui.Note("Mật khẩu từ 8–256 ký tự. Chỉ Biên mục khóa/mở đăng nhập độc giả."))),Ui.Card("Danh sách tài khoản",p.Grid("grid",260))),"Vai trò và quyền được máy chủ xác thực.",p.Take("Cấp tài khoản","Cấp tài khoản",true));
    }
    private static void Import(PageParts p)
    {
        Button choose=p.Take("Chọn Excel/CSV…","Chọn Excel / CSV"),preview=p.Take("Kiểm tra / xem trước","Kiểm tra và xem trước"),commit=p.Take("Xác nhận nhập dòng hợp lệ","Xác nhận nhập dòng hợp lệ",true),export=p.Take("Xuất dòng lỗi…","Xuất dòng lỗi");
        p.Page("Một quy trình nhập chung cho sinh viên và cán bộ/giảng viên từ danh sách do trường cung cấp.",Ui.Stack(Ui.Note("1. Chọn danh sách     →     2. Kiểm tra và xem trước     →     3. Xác nhận nhập"),Ui.Card("Danh sách trường",Ui.Stack(Ui.Actions(choose,preview),p.Text("summary",48),p.Grid("grid",330))),Ui.Note("Tối đa 500 dòng, 10 MiB. Chỉ nhập dòng hợp lệ sau khi xác nhận; ô trống khi cập nhật giữ nguyên giá trị cũ.","warn")),"Kiểm tra số dòng và lỗi trước khi nhập.",export,commit);
    }
    private static void ReaderReport(PageParts p)
    {
        var tabs=new TabControl{Height=UiTheme.Px(365)};foreach(var (name,key) in new[]{("Thống kê","groupsGrid"),("Danh sách đã lọc","readersGrid"),("Nhật ký độc giả","activityGrid")}){var tab=new TabPage(name);var grid=p.Get<Control>(key);grid.Dock=DockStyle.Fill;tab.Controls.Add(grid);tabs.TabPages.Add(tab);}
        p.Page("Lọc hồ sơ theo đối tượng, khoa, ngành. Kỳ ngày chỉ lọc nhật ký độc giả, không lọc tổng hồ sơ theo ngày tạo.",Ui.Stack(new UiColumns(p.Field("typeBox","Đối tượng"),p.Field("facultyBox","Tên khoa chính xác")),p.Field("majorBox","Tên ngành chính xác"),new UiColumns(p.Field("fromPicker","Nhật ký từ"),p.Field("toPicker","Nhật ký đến")),p.Actions("Tạo báo cáo","Xuất CSV"),p.Text("summaryLabel",50),Ui.Card("Độc giả theo đối tượng",tabs)),"Nếu vượt giới hạn 5.000 hồ sơ, thu hẹp bộ lọc trước khi xuất.");
    }
    private static void Administration(PageParts p)
    {
        if(p.Form.WorkspaceRoute=="audit")
            p.Page("Đối chiếu ai thực hiện, lúc nào và nội dung thay đổi. Thông tin chi tiết mở khi cần hỗ trợ.",Ui.Stack(new UiColumns(p.Field("fromPicker","Từ ngày"),p.Field("toPicker","Đến ngày")),p.Actions("Tra cứu"),Ui.Card("Nhật ký thao tác",p.Grid("auditGrid",380))),"Không hiển thị mật khẩu trong nhật ký.");
        else
        {
            p.Take("Tra cứu"); // The audit action belongs to the dedicated audit route.
            p.Get<TextBox>("configurationText").Font=UiTheme.Font(14);
            p.Page("Xem quy định đang áp dụng và các nội dung chờ thư viện xác nhận. Cấu hình hiện có là chỉ đọc.",Ui.Stack(Ui.Card("Quy tắc phục vụ",PolicyView.Create(p.Get<TextBox>("configurationText"))),Ui.Card("Cần thư viện xác nhận",Ui.Grid(p.Get<Control>("pendingList"),150))),"Thay đổi cấu hình thực hiện trên máy chủ theo quy trình quản trị.");
        }
    }
    private static void Backup(PageParts p)=>p.Page("Tạo bản sao trước khi phục hồi. Phục hồi có bước kiểm tra và xác nhận riêng.",Ui.Stack(Ui.Card("Bản sao lưu",Ui.Stack(p.Text("summary",70),Ui.Grid(p.Get<Control>("backupsList"),300),p.Actions("Tải danh sách"))),Ui.Note("Phục hồi ảnh hưởng dữ liệu đang dùng. Máy chủ tạo bản sao an toàn, chặn ghi và yêu cầu đăng nhập lại sau khi hoàn tất.","warn")),"Chọn đúng bản sao và nhập câu xác nhận kèm tên cơ sở dữ liệu.",p.Button("createButton","Tạo bản sao mới",true),p.Button("restoreButton","Phục hồi bản đã chọn"));
    private static void CatalogList(PageParts p)
    {
        var title=p.Form is CopyForm?"Danh sách bản sách":p.Form is LocationForm?"Vị trí lưu trữ":"Danh mục đầu tài liệu";
        Button search=p.Take("Tìm / tải lại","Tìm / tải lại"),add=p.Take("Thêm mới",p.Form is CopyForm?"Thêm bản sách":p.Form is LocationForm?"Thêm dãy / ngăn":"Thêm đầu tài liệu",true),edit=p.Take("Xem / sửa","Xem / sửa");
        p.Page(p.Form is LocationForm?"Thư viện có một tầng và một phòng. Chỉ quản lý dãy kệ và ngăn.":"Tìm theo mã hoặc tên, chọn dòng để xem/sửa. Các thay đổi được máy chủ kiểm tra trước khi lưu.",Ui.Stack(p.Field("query",p.Form is CopyForm?"Mã vạch / số ĐKCB / nhan đề":"Tìm mã hoặc tên"),Ui.Actions(search,add,edit),Ui.Card(title,Ui.Stack(p.Grid("Grid",350),p.Actions("Trang trước","Trang sau"),p.Text("status",32)))),p.Form is CopyForm?"Ký hiệu xếp giá và vị trí vật lý là hai thông tin riêng.":"Một đầu tài liệu có thể có nhiều bản sách.");
    }
    private static void Projects(PageParts p)
    {
        Button choose=p.Take("Chọn đồ án/luận văn","Chọn đầu tài liệu"),save=p.Take("Lưu hồ sơ","Lưu hồ sơ đề tài",true);
        p.Page("Chọn đầu tài liệu đã có loại Đồ án / Luận văn; bổ sung ngành, khóa, sinh viên thực hiện và người hướng dẫn.",Ui.Stack(Ui.Card("Hồ sơ đề tài",Ui.Stack(Ui.Actions(choose,p.Take("Tải lại","Tải lại")),new UiColumns(p.Field("major","Ngành đào tạo"),p.Field("course","Khóa học")),p.Actions("Chọn ngành"))),Ui.Card("Thành viên và hướng dẫn",Ui.Stack(p.Actions("Thêm sinh viên","Thêm hướng dẫn","Bỏ thành viên"),p.Grid("members",240))),Ui.Card("Tệp PDF",Ui.Stack(Ui.Grid(p.Get<Control>("files"),140),p.Actions("Thêm PDF","Tải/mở PDF"),Ui.Note("Lưu hồ sơ trước khi tải PDF, tối đa 20 MiB/tệp. Tệp được chuyển qua máy chủ.")))),"Thành viên lấy từ hồ sơ trường đã nhập.",save);
    }
    private static void Inventory(PageParts p,StocktakeForm form)
    {
        Label locationLabel=Ui.Label("Toàn bộ kho",14),actualLabel=Ui.Label("Chưa chọn vị trí thực tế",14);
        void LocationChanged(){var loc=form.UiLocation;locationLabel.Text=loc is null?"Toàn bộ kho":$"Dãy {loc.DayKe} · Ngăn {loc.Ngan}";actualLabel.Text=loc is null?"Chưa chọn vị trí thực tế":locationLabel.Text;}
        p.Get<Label>("Status").TextChanged+=(_,_)=>LocationChanged();
        Button choose=p.Take("Chọn vị trí","Chọn dãy / ngăn"),all=p.Take("Toàn kho","Toàn bộ kho"),create=p.Take("Lập danh sách","Lập danh sách dự kiến",true);
        Button view=p.Take("Xem đợt","Mở đợt đã chọn"),begin=p.Take("Bắt đầu kiểm","Bắt đầu kiểm",true),cancel=p.Take("Hủy đợt","Hủy đợt kiểm kê");UiTheme.DangerButton(cancel);
        Button scan=p.Take("Ghi nhận quét","Ghi nhận đã thấy"),close=p.Take("Chốt kiểm kê","Chốt đợt kiểm kê",true),export=p.Take("Xuất toàn bộ đợt","Xuất kết quả CSV");
        var actual=Ui.Button("Đổi vị trí thực tế",()=>choose.PerformClick());
        p.Page("Lập đợt với danh sách cố định, bắt đầu kiểm, quét vị trí thực tế rồi chốt hoặc hủy đợt.",Ui.Stack(Ui.Note("1. Lập đợt     →     2. Bắt đầu kiểm     →     3. Đối chiếu     →     4. Chốt / xuất"),Ui.Card("Đợt kiểm kê",Ui.Stack(new UiColumns(p.Field("name","Tên đợt kiểm kê *"),Ui.Field("Phạm vi vị trí",locationLabel)),Ui.Actions(choose,all,create),p.Grid("rounds",155),Ui.Actions(view,begin,cancel),p.Actions("Tải đợt","Đợt trước","Đợt sau"))),Ui.Note("Danh sách dự kiến giữ nguyên từ lúc lập đợt; loại sách đang mượn và đã thanh lý. Hư hỏng vẫn có thể thuộc danh sách.","warn"),Ui.Card("Đối chiếu tại kho",Ui.Stack(new UiColumns(p.Field("barcode","Mã vạch / số ĐKCB"),Ui.Field("Vị trí thực tế *",actualLabel)),p.Text("damaged",30),Ui.Actions(actual,scan),p.Grid("details",280),p.Actions("Chi tiết trước","Chi tiết sau"))),Ui.Note("Chốt ghi thiếu cho bản chưa kiểm, không tự đổi trạng thái bản sách thành mất. Có bản chưa kiểm phát sinh khoản mượn: chờ trả để kiểm hoặc hủy đợt.","warn")),"Xem đúng đợt trước khi quét. Không được quét lại đợt đã chốt/hủy.",export,close);
    }
    private static void Disposal(PageParts p)
    {
        Button propose=p.Take("Biên mục · Đề nghị","Lập đề nghị thanh lý",true),approve=p.Take("Quản lý · Duyệt/chốt","Duyệt/chốt thanh lý",true),reject=p.Take("Quản lý · Từ chối","Từ chối đề nghị");UiTheme.DangerButton(reject);
        propose.Visible=p.Role=="BIEN_MUC";approve.Visible=reject.Visible=p.Role=="QUAN_LY_THU_VIEN";
        p.Page("Biên mục lập đề nghị. Quản lý duyệt và chốt trong một lần xác nhận, hoặc từ chối có căn cứ.",Ui.Stack(Ui.Card("Đề nghị thanh lý",Ui.Stack(p.Field("search","Mã bản sách / lý do"),p.Actions("Tải danh sách"),p.Grid("grid",350),p.Actions("Trang trước","Trang sau"))),Ui.Note("Không thanh lý bản đang mượn hoặc đã thanh lý. Nếu liên kết kiểm kê, bản sách phải thuộc đợt đã hoàn tất.","warn")),"Duyệt/chốt cập nhật sách thành đã thanh lý và giữ lịch sử chứng từ.",propose,reject,approve);
    }
    private static void StockReport(PageParts p)=>p.Page("Không chọn ngày: tồn kho hiện tại. Chọn ngày: lọc theo ngày nhập bản sách; loại các bản chưa biết ngày nhập.",Ui.Stack(new UiColumns(p.Field("from","Ngày nhập từ (tùy chọn)"),p.Field("to","Ngày nhập đến (tùy chọn)")),new UiColumns(p.Field("type","Loại tài liệu"),p.Field("ddc","Mã DDC chính xác")),p.Actions("Lập báo cáo","Xuất CSV","Báo cáo kiểm kê"),Ui.Card("Tài liệu và số bản",p.Grid("grid",350))),"Phân biệt số đầu tài liệu và số bản; không cộng trùng do MARC.");
    private static void Labels(PageParts p)
    {
        var preview=new Panel{Height=UiTheme.Px(230),BackColor=Color.White};preview.Paint+=(_,e)=>{if(p.Get<DataGridView>("grid").CurrentRow?.DataBoundItem is CopyItem copy){try{LabelRenderer.Draw(e.Graphics,copy,new(15,20,Math.Max(200,preview.Width-30),145));}catch(InvalidOperationException ex){TextRenderer.DrawText(e.Graphics,ex.Message,UiTheme.Font(),preview.ClientRectangle,UiTheme.Primary);}}else TextRenderer.DrawText(e.Graphics,"Chọn bản sách để xem nhãn",UiTheme.Font(),preview.ClientRectangle,UiTheme.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);};
        p.Get<DataGridView>("grid").SelectionChanged+=(_,_)=>preview.Invalidate();
        p.Page("Chọn các bản sách, kiểm tra nhãn mã vạch và nhãn gáy ghép trên trang A4 hai cột.",new UiColumns(Ui.Card("Chọn bản sách",Ui.Stack(p.Actions("Thêm bản sách","Bỏ dòng"),p.Grid("grid",330))),Ui.Card("Xem trước nhãn",Ui.Stack(preview,Ui.Note("Barcode Code 128 thật, 1–40 ký tự ASCII in được. Kiểm tra bằng máy quét và máy in khi nghiệm thu.")))){FirstFraction=.6f},"Kiểm tra khổ giấy và độ rõ trước khi in số lượng lớn.",p.Take("Xem trước/in","Xem bản in",true));
    }
}

internal sealed class PageParts
{
    public StyledForm Form{get;}
    private readonly Dictionary<string,Control> fields;
    private readonly List<Button> buttons;
    private readonly HashSet<Button> used=[];
    public IReadOnlyList<Control> Original{get;}
    public string Role=>Form.TopLevelControl is Forms.MainForm main?main.CurrentSession?.Role??"":Form.AccessibleDescription??"";
    public PageParts(StyledForm form,Dictionary<string,Control> fields)
    {
        Form=form;this.fields=fields;Original=UiTheme.Descendants(form).ToArray();buttons=Original.OfType<Button>().ToList();
        foreach(var (key,input) in fields){if(string.IsNullOrEmpty(input.Name))input.Name=key;}
        var roots=form.Controls.Cast<Control>().ToArray();form.Disposed+=(_,_)=>{foreach(var root in roots)if(root.Parent is null&&!root.IsDisposed)root.Dispose();};
    }
    public T Get<T>(string key) where T:Control=>fields.TryGetValue(key,out var value)?(T)value:throw new InvalidOperationException($"Thiếu control {Form.GetType().Name}.{key}");
    public Control Field(string key,string title,int height=42)=>Ui.Field(title,Get<Control>(key),height);
    public Control Text(string key,int height){var input=Get<Control>(key);input.Dock=DockStyle.None;input.Height=UiTheme.Px(height);if(input is Label label){label.AutoSize=false;label.Padding=Padding.Empty;label.TextAlign=ContentAlignment.MiddleLeft;}return input;}
    public Control Grid(string key,int height)=>Ui.Grid(Get<Control>(key),height);
    public Button Button(string key,string title,bool primary=false){var button=Get<Button>(key);used.Add(button);button.Text=title;if(primary)UiTheme.PrimaryButton(button);return button;}
    public Button Take(string oldTitle,string? title=null,bool primary=false){var button=buttons.FirstOrDefault(b=>!used.Contains(b)&&b.Text==oldTitle)??throw new InvalidOperationException($"Thiếu nút {oldTitle} trên {Form.GetType().Name}");used.Add(button);if(title is not null)button.Text=title;if(primary)UiTheme.PrimaryButton(button);return button;}
    public Control Actions(params string[] titles)=>Ui.Actions(titles.Select(title=>Take(title)).ToArray());
    public void Page(string intro,Control content,string footer,params Button[] actions)
    {
        var rest=buttons.Where(b=>!used.Contains(b)).ToArray();
        if(rest.Length>0)content=Ui.Stack(content,Ui.Actions(rest));
        if(fields.TryGetValue("Status",out var status)){status.Dock=DockStyle.None;status.Height=42;content=Ui.Stack(content,status);}
        Ui.Page(Form,intro,content,Ui.Footer(footer,actions));
    }
}

internal sealed class BorrowIdentity : Panel
{
    private readonly BorrowForm source;
    private readonly Label name=Ui.Label("Chưa chọn độc giả",17,true),code=Ui.Label("Nhập mã trường rồi nhấn Tìm độc giả",12),active=Ui.Label("—",14,true),days=Ui.Label("—",14,true),permission=Ui.Label("—",14,true),debt=Ui.Label("—",14,true),message=Ui.Label("",13);
    private readonly Label[] factLabels=[Ui.Label("Đang mượn",11),Ui.Label("Thời hạn mượn",11),Ui.Label("Quyền mượn",11),Ui.Label("Khoản chưa thanh toán",11)];
    public BorrowIdentity(BorrowForm source,Label notification)
    {
        this.source=source;Height=UiTheme.Px(265);BackColor=Color.White;Controls.AddRange([name,code,active,days,permission,debt,message]);Controls.AddRange(factLabels);foreach(var label in factLabels)label.ForeColor=UiTheme.Muted;
        notification.TextChanged+=(_,_)=>UpdateIdentity();UpdateIdentity();
    }
    private void UpdateIdentity()
    {
        var r=source.UiReader;name.Text=r?.FullName??"Chưa chọn độc giả";code.Text=r is null?"Nhập hoặc quét mã trường rồi nhấn Enter.":$"{r.ReaderCode} · {UiText.Display(r.ReaderType)}";
        active.Text=r is null?"—":$"{r.ActiveBorrowCount} / {r.MaxBorrowLimit} nhan đề";days.Text=r is null?"—":$"{r.LoanDays} ngày";permission.Text=r is null?"—":r.CanBorrow?"Được phép mượn":"Đang bị khóa";debt.Text=r is null?"—":$"{r.UnpaidFineTotal:N0} đ";
        message.Text=r is null?"Dùng thẻ trường để định danh.":r.UnpaidFineTotal>0||r.OverdueCount>0?"Cần xử lý quá hạn / khoản phạt trước khi mượn tiếp.":"Kiểm tra khoản quá hạn và hạn mức trước khi thêm sách.";message.BackColor=Color.FromArgb(234,245,237);message.Padding=new Padding(10);message.ForeColor=UiTheme.Success;
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);var half=(Width-UiTheme.Px(12))/2;name.SetBounds(0,UiTheme.Px(10),Width,UiTheme.Px(26));code.SetBounds(0,UiTheme.Px(39),Width,UiTheme.Px(35));active.SetBounds(0,UiTheme.Px(96),half,UiTheme.Px(30));days.SetBounds(half+UiTheme.Px(12),UiTheme.Px(96),half,UiTheme.Px(30));permission.SetBounds(0,UiTheme.Px(154),half,UiTheme.Px(36));debt.SetBounds(half+UiTheme.Px(12),UiTheme.Px(154),half,UiTheme.Px(36));message.SetBounds(0,UiTheme.Px(203),Width,UiTheme.Px(62));
        for(int i=0;i<factLabels.Length;i++)factLabels[i].SetBounds(i%2==0?0:half+UiTheme.Px(12),UiTheme.Px(i<2?77:134),half,UiTheme.Px(20));
    }
}
