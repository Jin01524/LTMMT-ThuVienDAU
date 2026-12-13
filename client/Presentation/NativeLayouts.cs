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
            case "reserve":Reserve(p,(ReserveForm)form);break;
            case "return":Return(p);break;
            case "renew":Renew(p);break;
            case "history":History(p);break;
            case "collection":Collection(p);break;
            case "violations":Violations(p,(Circulation.VP01.ViolationCalcForm)p.Form);break;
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
            case "projects":Projects(p,(ProjectForm)form);break;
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
        Button find=p.Button("_btnFindReader","Tìm kiếm"),add=p.Button("_btnAddCopy","Thêm vào phiếu");
        Button submit=p.Button("_btnSubmit","Lập phiếu mượn",true),reset=p.Button("_btnReset","Làm phiếu mới");
        var identity=Ui.Stack(new UiInputRow(p.Field("_txtReaderCode","Mã sinh viên / mã cán bộ"),find),new BorrowIdentity(form,p.Get<Label>("_lblReaderInfo")));
        var left=Ui.Stack(Ui.Card("Tìm độc giả",identity,1),Ui.Note("Thông thường: SV tối đa 2 nhan đề / 10 ngày; CB tối đa 3 nhan đề / 15 ngày.\nHọc tập / nghiên cứu: 1 học kỳ (4–5 tháng). Đặt trước cũng tính 1 lần mượn."));
        Label selected=Ui.Label("Chưa chọn độc giả",15,true),due=Ui.Label("Chọn độc giả trước",16,true);
        var grid=p.Get<DataGridView>("_grid");
        p.Button("_btnRemoveCopy","Bỏ dòng đang chọn");
        grid.Columns["Condition"]!.Visible=false;grid.Columns["RegNo"]!.HeaderText="Số ĐKCB";
        grid.Columns.Add(new DataGridViewLinkColumn{Name="UiRemove",HeaderText="Thao tác",Text="Bỏ khỏi phiếu",UseColumnTextForLinkValue=true,LinkColor=UiTheme.Primary,ActiveLinkColor=UiTheme.Primary,TrackVisitedState=false});
        grid.CellContentClick+=(_,e)=>{if(e.RowIndex>=0&&grid.Columns[e.ColumnIndex].Name=="UiRemove"&&form.UiCanBorrow)form.UiRemoveCopy(e.RowIndex);};
        var copyCard=Ui.Card("Thêm sách vào phiếu",Ui.Stack(new UiInputRow(p.Field("_txtBarcode","Mã ĐKCB"),add),p.Grid("_grid",220)),2);
        var purposeField=p.Field("_cboPurpose","Mục đích mượn");
        var monthsField=p.Field("_cboSemesterMonths","Thời hạn (1 học kỳ)");
        var noteField=p.Field("_txtPurposeNote","Ghi chú học tập / nghiên cứu (tùy chọn)");
        var purposeStack=Ui.Stack(purposeField,monthsField,noteField,selected,due);
        var purposeCard=Ui.Card("Mục đích mượn & kiểm tra phiếu",purposeStack,3);
        void UpdateSummary()
        {
            var r=form.UiReader;
            bool canBorrow=form.UiCanBorrow;
            bool study=canBorrow&&form.UiIsStudyBorrow;
            monthsField.Visible=study;
            noteField.Visible=study;
            copyCard.Enabled=canBorrow;
            purposeCard.Enabled=canBorrow;
            selected.Text=r is null?"Chưa chọn độc giả":!canBorrow?"Độc giả chưa đủ điều kiện mượn sách":$"Đã chọn {form.UiCartCount} / {Math.Max(0,r.MaxBorrowLimit-r.ActiveBorrowCount-r.ActiveReservationCount)} nhan đề có thể mượn";
            due.Text=r is null?"Chọn độc giả trước":!canBorrow?"Bị chặn mượn sách":$"Hạn trả dự kiến: {form.UiExpectedDueDate(r):dd/MM/yyyy} ({form.UiDurationLabel(r)})";
            purposeStack.PerformLayout();
            purposeCard.PerformLayout();
        }
        grid.RowsAdded+=(_,_)=>UpdateSummary();grid.RowsRemoved+=(_,_)=>UpdateSummary();p.Get<Label>("_lblReaderInfo").TextChanged+=(_,_)=>UpdateSummary();
        var cboPurpose=p.Get<ComboBox>("_cboPurpose");var cboMonths=p.Get<ComboBox>("_cboSemesterMonths");
        cboPurpose.SelectedIndexChanged+=(_,_)=>UpdateSummary();cboMonths.SelectedIndexChanged+=(_,_)=>UpdateSummary();
        form.UiStateChanged+=UpdateSummary;
        UpdateSummary();
        var right=Ui.Stack(copyCard,purposeCard);
        p.Page("",new UiColumns(left,right){FirstFraction=.36f,StackBelow=850},"",reset,submit);
    }
    private static void Reserve(PageParts p,ReserveForm form)
    {
        var matchBtn=p.Button("_btnMatchCode","Kiểm tra mã");
        var confirmLoanBtn=p.Button("_btnConfirmLoan","Xác nhận cho mượn & in phiếu mượn",true);
        var matchCard=Ui.Card("Nhận sách theo mã phiếu đặt trước",Ui.Stack(
            new UiInputRow(p.Field("_txtMatchCode","Mã phiếu đặt trước (ví dụ: DT-000001)"),matchBtn),
            p.Text("_lblMatchInfo",56),
            Ui.Actions(confirmLoanBtn)));

        var findReaderBtn=p.Button("_btnFindReader","Tìm kiếm");
        var findTitleBtn=p.Button("_btnFindTitles","Tìm kiếm");
        var createReserveBtn=p.Button("_btnCreateReserve","Lập phiếu đặt trước & in phiếu",true);
        var purposeField=p.Field("_cboPurpose","Mục đích mượn dự kiến");
        var monthsField=p.Field("_cboSemesterMonths","Thời hạn (1 học kỳ)");
        var noteField=p.Field("_txtPurposeNote","Ghi chú học tập / nghiên cứu (tùy chọn)");
        var purposeRow=new UiColumns(purposeField,monthsField){StackBelow=600};
        var createStack=Ui.Stack(
            new UiInputRow(p.Field("_txtReaderCode","Mã sinh viên / mã cán bộ"),findReaderBtn),
            p.Text("_lblReaderInfo",34),
            purposeRow,
            noteField,
            new UiInputRow(p.Field("_txtTitleQuery","Tìm đầu sách đã hết bản (nhan đề / mã ĐKCB / mã đầu sách)"),findTitleBtn),
            p.Grid("_gridTitles",150),
            Ui.Actions(createReserveBtn));
        var createCard=Ui.Card("Lập phiếu đặt trước mới (đặt trước cũng tính 1 lần mượn)",createStack);

        var filterBtn=p.Button("_btnRefreshList","Tìm kiếm");
        var useMatchBtn=p.Button("_btnUseForMatch","Đối chiếu mã phiếu");
        var reprintBtn=p.Button("_btnReprintSlip","In lại phiếu đặt trước");
        var cancelBtn=p.Button("_btnCancelReserve","Hủy đặt trước");
        var listCard=Ui.Card("Danh sách phiếu đặt trước",Ui.Stack(
            new UiInputRow(p.Field("_txtListFilter","Lọc theo mã phiếu / mã thẻ / nhan đề"),filterBtn),
            p.Grid("_gridReservations",200),
            Ui.Actions(useMatchBtn,reprintBtn,cancelBtn)));

        var tabs=new TabControl{Name="reserveTabs",Height=UiTheme.Px(680)};
        var matchTab=new TabPage("Nhận sách đặt trước"){AutoScroll=true,BackColor=UiTheme.Canvas,Padding=UiTheme.Insets(10)};
        var createTab=new TabPage("Lập phiếu đặt trước"){AutoScroll=true,BackColor=UiTheme.Canvas,Padding=UiTheme.Insets(10)};
        var matchStack=Ui.Stack(matchCard,listCard);
        matchStack.Dock=DockStyle.Top;
        createCard.Dock=DockStyle.Top;
        matchTab.Controls.Add(matchStack);
        createTab.Controls.Add(createCard);
        tabs.TabPages.AddRange([matchTab,createTab]);
        form.SelectTabRequested+=index=>{if(index>=0&&index<tabs.TabCount)tabs.SelectedIndex=index;};

        void SyncReserveFields()
        {
            bool study=form.UiReaderEligible&&form.UiIsStudyPurpose;
            monthsField.Visible=study;
            noteField.Visible=study;
            purposeRow.PerformLayout();
            createStack.PerformLayout();
            createCard.PerformLayout();
        }
        form.UiStateChanged+=SyncReserveFields;
        p.Get<ComboBox>("_cboPurpose").SelectedIndexChanged+=(_,_)=>SyncReserveFields();
        SyncReserveFields();
        p.Page("",tabs,"");
    }
    private static void Return(PageParts p)
    {
        var scan=p.Button("_btnScan","Tìm và thêm sách trả");
        var fields=Ui.Stack(new UiColumns(p.Field("_txtBarcode","Mã ĐKCB"),p.Field("_cboOutcome","Kết quả trả")),p.Field("_txtNote","Ghi chú tình trạng"),Ui.Actions(scan,p.Button("_btnRemove","Bỏ khỏi danh sách")));
        p.Page("",Ui.Stack(Ui.Card("Tìm bản sách và kết quả trả",fields,1),Ui.Card("Danh sách chờ ghi nhận",Ui.Stack(p.Grid("_grid",280),p.Text("_lblSummary",46)),2)),"",p.Button("_btnReset","Làm danh sách mới"),p.Button("_btnGoViolations","Chuyển sang trang vi phạm"),p.Button("_btnSubmit","Ghi nhận danh sách trả",true));
    }
    private static void Renew(PageParts p)=>p.Page("",Ui.Stack(Ui.Card("Các khoản mượn đang mở",Ui.Stack(p.Field("keyword","Mã độc giả / số ĐKCB"),p.Actions("Tìm kiếm"),p.Grid("grid",270))),Ui.Card("Hạn trả mới và căn cứ",Ui.Stack(p.Text("limitHint",32),new UiColumns(p.Field("newDue","Hạn trả mới *"),p.Field("reason","Căn cứ gia hạn *")),p.Text("confirmed",42)))),"",p.Button("save","Xác nhận gia hạn",true));
    private static void History(PageParts p)
    {
        var kind=p.Original.OfType<ComboBox>().First(x=>!ReferenceEquals(x,p.Get<Control>("_cboStatus")));
        var id=p.Original.OfType<NumericUpDown>().First();
        p.Page("",Ui.Stack(new UiColumns(p.Field("_txtKeyword","Mã độc giả / số phiếu / số ĐKCB"),p.Field("_cboStatus","Trạng thái")),new UiColumns(p.Field("_dtFrom","Từ ngày mượn"),p.Field("_dtTo","Đến ngày mượn")),p.Text("_chkDate",30),Ui.Actions(p.Button("_btnSearch","Tìm kiếm",true)),Ui.Card("Các khoản mượn",Ui.Stack(p.Grid("_grid",330),p.Text("_lblStats",35))),Ui.Card("In lại chứng từ",Ui.Stack(new UiColumns(Ui.Field("Loại chứng từ",kind),Ui.Field("Số phiếu",id)),p.Actions("Xem / In lại")))),"");
    }
    private static void Collection(PageParts p)
    {
        var left=Ui.Card("Danh sách vi phạm & thu tiền",Ui.Stack(new UiColumns(p.Field("_txtKeyword","Mã độc giả / họ tên / số ĐKCB / mã VP"),p.Field("_cboStatusFilter","Trạng thái")),Ui.Actions(p.Button("_btnSearch","Tìm kiếm")),p.Grid("_grid",340)));
        var right=Ui.Card("Xác nhận thu tiền",Ui.Stack(p.Field("_cboMethod","Hình thức đã nhận"),p.Field("_txtNote","Ghi chú / tham chiếu thu"),p.Text("_lblTotal",70),Ui.Note("Các vi phạm đã xử lý / đã hủy vẫn hiển thị để đối chiếu. Chỉ tick chọn thu các khoản Chưa xử lý của cùng một độc giả.","warn")));
        p.Page("",new UiColumns(left,right){FirstFraction=.6f,StackBelow=850},"",p.Button("_btnCollect","Xác nhận đã thu tiền",true));
    }
    private static void Violations(PageParts p,Circulation.VP01.ViolationCalcForm form)
    {
        var stepIndicator=Ui.Label("",14,true,42);
        stepIndicator.Padding=new Padding(UiTheme.Px(14),UiTheme.Px(8),UiTheme.Px(14),UiTheme.Px(8));
        stepIndicator.BackColor=Color.FromArgb(248,245,243);
        stepIndicator.ForeColor=UiTheme.Primary;

        var list=Ui.Card("Tìm và chọn khoản vi phạm",Ui.Stack(new UiInputRow(p.Field("keyword","Mã độc giả / số ĐKCB"),p.Take("Tìm kiếm")),p.Grid("grid",330)),step:1);
        var summaryLbl=p.Text("selectedSummary",54);
        summaryLbl.ForeColor=UiTheme.Text;
        var fields=Ui.Card("Thông tin bồi thường và căn cứ quyết định",Ui.Stack(
            summaryLbl,
            new UiColumns(p.Field("method","Hình thức bồi thường"),p.Field("price","Giá tương đương (nếu chưa có giá bìa)")),
            new UiColumns(p.Field("amount","Chi phí hỏng trang"),p.Field("basis","Căn cứ quyết định *")),
            Ui.Note("Sinh viên quá hạn: 2.000 đồng/ngày/cuốn, loại ngày lễ/Tết đã xác nhận. Cán bộ quá hạn: thông báo đơn vị.","warn")),step:2);

        var view=Ui.Button("Xem phiếu / hủy hiệu lực",()=>Navigate(p.Form,"void-violation"));
        var backBtn=Ui.Button("Quay lại",()=>form.RequestStep(1));backBtn.Name="violationBackButton";
        var nextBtn=Ui.Button("Lập vi phạm",()=>
        {
            if(!form.HasSelection){UiDialog.Show(form,"Vui lòng click chọn một hàng trong bảng danh sách trước khi lập vi phạm.","Vi phạm và bồi thường",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            form.RequestStep(2);
        },true);
        nextBtn.Name="violationNextButton";
        var confirmBtn=p.Button("save","Xác nhận",true);
        var stack=Ui.Stack(stepIndicator,list,fields);
        var historyCard=Ui.Card("Danh sách phiếu vi phạm đã lập (kể cả đã xử lý & đã hủy)",Ui.Stack(
            new UiColumns(p.Field("historyKeyword","Mã độc giả / họ tên / số ĐKCB / mã VP"),p.Field("historyStatusFilter","Trạng thái")),
            Ui.Actions(p.Button("historySearch","Tìm kiếm")),
            p.Grid("historyGrid",340)));

        var tabs=new TabControl{Name="violationsTabs",Height=UiTheme.Px(620)};
        var createTab=new TabPage("Lập phiếu vi phạm"){AutoScroll=true,BackColor=UiTheme.Canvas,Padding=UiTheme.Insets(10)};
        var listTab=new TabPage("Danh sách vi phạm đã lập"){AutoScroll=true,BackColor=UiTheme.Canvas,Padding=UiTheme.Insets(10)};
        stack.Dock=DockStyle.Top;
        historyCard.Dock=DockStyle.Top;
        createTab.Controls.Add(stack);
        listTab.Controls.Add(historyCard);
        tabs.TabPages.AddRange([createTab,listTab]);

        void ApplyStep(int step)
        {
            bool onCreate=tabs.SelectedIndex==0;
            stepIndicator.Text=step==1
                ?"Bước 1 / 2 · Nhập tìm kiếm, chọn khoản vi phạm rồi bấm Lập vi phạm"
                :"Bước 2 / 2 · Nhập hình thức bồi thường, giá, chi phí, căn cứ quyết định rồi bấm Xác nhận";
            list.Visible=step==1;
            fields.Visible=step==2;
            view.Visible=onCreate&&p.Role=="QUAN_LY_THU_VIEN"&&step==1;
            nextBtn.Visible=onCreate&&step==1;
            nextBtn.Enabled=form.HasSelection;
            backBtn.Visible=onCreate&&step==2;
            confirmBtn.Visible=onCreate&&step==2;
            stack.PerformLayout();
        }

        tabs.SelectedIndexChanged+=(_,_)=>ApplyStep(form.UiStep);
        form.StepChanged+=ApplyStep;
        form.SelectionStateChanged+=()=>{nextBtn.Enabled=form.HasSelection;};
        var buttons=new List<Button>();
        if(p.Role=="QUAN_LY_THU_VIEN")buttons.Add(view);
        buttons.Add(backBtn);
        buttons.Add(nextBtn);
        buttons.Add(confirmBtn);
        ApplyStep(1);
        p.Page("",tabs,"",buttons.ToArray());
    }
    private static void VoidViolation(PageParts p)
    {
        var danger=p.Button("_btnVoid","Hủy hiệu lực phiếu");UiTheme.DangerButton(danger);
        p.Get<CheckBox>("_chkShowVoided").Visible=false;
        p.Page("",Ui.Stack(Ui.Card("Danh sách vi phạm (kể cả đã xử lý & đã hủy)",Ui.Stack(new UiColumns(p.Field("_txtKeyword","Mã độc giả / họ tên / số ĐKCB / mã VP"),p.Field("_cboStatusFilter","Trạng thái")),Ui.Actions(p.Button("_btnSearch","Tìm kiếm")),p.Grid("_grid",330))),Ui.Card("Hủy hiệu lực phiếu vi phạm (chỉ áp dụng phiếu chưa hủy)",p.Field("_txtReason","Lý do hủy *"))),"",danger);
    }
    private static void Room(PageParts p)
    {
        p.Button("_btnScan","");
        p.Page("",Ui.Stack(
            Ui.Note("Độc giả đọc tài liệu tại chỗ tự do, không cần quét thẻ khi vào thư viện và không giới hạn số cuốn; chỉ quét thẻ khi mượn mang về ở mục Mượn sách."),
            Ui.Card("Bạn đọc trong phòng",Ui.Stack(p.Text("_chkOnlyInside",32),Ui.Actions(p.Button("_btnRefresh","Tải danh sách")),p.Grid("_grid",320)))),"");
    }
    private static void Feedback(PageParts p)
    {
        p.Get<TextBox>("_txtContent").Multiline=true;p.Get<TextBox>("_txtReply").Multiline=true;
        var submit=p.Button("_btnSubmit","Gửi phản hồi",true);
        var process=p.Button("_btnProcess","Đánh dấu đã xử lý",true);
        var send=Ui.Card("Gửi phản hồi",Ui.Stack(new UiColumns(p.Field("_txtReaderCode","Mã trường người gửi *"),p.Field("_cboType","Loại nội dung")),new UiColumns(p.Field("_txtSubject","Tiêu đề *"),p.Field("_numTitleId","Mã đầu tài liệu (0: không gắn)")),p.Field("_numRating","Điểm đánh giá (1–5)"),p.Field("_txtContent","Nội dung *",100),Ui.Actions(submit)));
        var statusFilter=p.Field("_cboFilterStatus","Trạng thái");
        statusFilter.Visible=false;
        var list=Ui.Card(p.Role=="DOC_GIA"?"Phản hồi của tôi":"Danh sách phản hồi",Ui.Stack(new UiColumns(p.Field("_txtSearch","Tìm mã / tên / tiêu đề"),p.Field("_cboFilterType","Loại")),Ui.Actions(p.Button("_btnLoad","Tìm kiếm")),p.Grid("_grid",300)));
        var processCard=Ui.Card("Xử lý phản hồi",Ui.Stack(p.Field("_cboProcessStatus","Trạng thái xử lý"),p.Field("_txtReply","Nội dung phản hồi *",95),Ui.Actions(process)));
        var isManager=p.Role=="QUAN_LY_THU_VIEN";
        var children=new List<Control>();
        if(!isManager)children.Add(send);
        else{submit.Visible=false;send.Visible=false;}
        children.Add(list);
        process.Visible=false;
        processCard.Visible=false;
        p.Form.Disposed+=(_,_)=>{if(send.Parent is null&&!send.IsDisposed)send.Dispose();if(statusFilter.Parent is null&&!statusFilter.IsDisposed)statusFilter.Dispose();if(processCard.Parent is null&&!processCard.IsDisposed)processCard.Dispose();};
        p.Page("",Ui.Stack(children.ToArray()),"");
    }
    private static void CirculationReport(PageParts p)=>p.Page("",Ui.Stack(new UiColumns(p.Field("_dtFrom","Từ ngày"),p.Field("_dtTo","Đến ngày")),Ui.Actions(p.Button("_btnLoad","Xem báo cáo",true)),new UiColumns(Ui.Card("Lưu thông",p.Text("_lblCardCirculation",160)),Ui.Card("Quá hạn / phòng đọc",p.Text("_lblCardOverdueRoom",160)),Ui.Card("Khoản thu",p.Text("_lblCardFinance",160))),Ui.Card("Chi tiết theo ngày",p.Grid("_grid",300))),"");
    private static void Readers(PageParts p)
    {
        p.Page("",Ui.Stack(p.Field("searchBox","Tìm mã trường hoặc họ tên (để trống xem tất cả)"),p.Actions("Tìm kiếm"),Ui.Card("Danh sách độc giả",p.Grid("grid",340))),"");
    }
    private static void ReaderAccounts(PageParts p)
    {
        var grid=p.Get<DataGridView>("grid");
        grid.DataBindingComplete+=(_,_)=>
        {
            if(grid.Columns["ReaderId"] is DataGridViewColumn rid)rid.Visible=false;
            if(grid.Columns["ReaderCode"] is DataGridViewColumn code)code.Visible=false;
        };
        grid.CellFormatting+=(_,e)=>
        {
            if(e.RowIndex<0||e.ColumnIndex<0||grid.Columns[e.ColumnIndex].DataPropertyName!="Username")return;
            if(grid.Rows[e.RowIndex].DataBoundItem is Models.ReaderAccountItem item
                &&!string.IsNullOrWhiteSpace(item.ReaderCode)
                &&!string.Equals(item.ReaderCode,item.Username,StringComparison.OrdinalIgnoreCase))
            {
                e.Value=$"{item.Username} ({item.ReaderCode})";
                e.FormattingApplied=true;
            }
        };
        var reason=p.Original.OfType<TextBox>().Single();Button lockButton=p.Take("Khóa tài khoản","Khóa đăng nhập"),unlock=p.Take("Mở tài khoản","Mở đăng nhập");
        if(p.Role=="QUAN_TRI")
        {
            p.Page("",Ui.Stack(Ui.Card("Tài khoản độc giả",p.Grid("grid",330)),Ui.Card("Thay đổi đăng nhập",Ui.Stack(Ui.Field("Lý do *",reason),Ui.Actions(lockButton,unlock)))),"");
        }
        else
        {
            reason.Visible=lockButton.Visible=unlock.Visible=false;
            p.Page("",Ui.Stack(Ui.Card("Tài khoản độc giả",p.Grid("grid",380))),"");
        }
    }
    private static void Provision(PageParts p)
    {
        var accountGrid=p.Get<DataGridView>("grid");
        accountGrid.DataBindingComplete+=(_,_)=>{if(accountGrid.Columns["ReaderId"] is DataGridViewColumn rid){rid.HeaderText="ID độc giả";rid.Visible=false;}};
        p.Get<ComboBox>("roleBox");
        var reader=p.Get<NumericUpDown>("readerIdBox");
        reader.Enabled=false;
        reader.Visible=false;
        p.Page("",Ui.Stack(Ui.Card("Cấp tài khoản cán bộ",Ui.Stack(new UiColumns(p.Field("usernameBox","Tên đăng nhập *"),p.Field("roleBox","Vai trò cán bộ *")),new UiColumns(p.Field("passwordBox","Mật khẩu ban đầu *"),p.Field("confirmPasswordBox","Nhập lại mật khẩu *")),Ui.Note("Quản trị chỉ cấp tài khoản cán bộ (mật khẩu từ 8–256 ký tự). Tài khoản độc giả được cấp khi nhập danh sách trường."))),Ui.Card("Danh sách tài khoản",p.Grid("grid",280))),"",p.Take("Cấp tài khoản","Cấp tài khoản",true));
    }
    private static void Import(PageParts p)
    {
        Button choose=p.Take("Chọn Excel/CSV…","Chọn Excel / CSV"),preview=p.Take("Kiểm tra / xem trước","Kiểm tra và xem trước"),commit=p.Take("Xác nhận nhập dòng hợp lệ","Xác nhận nhập dòng hợp lệ",true),export=p.Take("Xuất dòng lỗi…","Xuất dòng lỗi");
        p.Page("",
            Ui.Stack(
                Ui.Note("1. Chọn danh sách     →     2. Kiểm tra và xem trước     →     3. Nhập hồ sơ và cấp tài khoản"),
                Ui.Card("Danh sách trường", Ui.Stack(Ui.Actions(choose,preview),p.Text("summary",48),p.Grid("grid",330)))),
            "",export,commit);
    }
    private static void ReaderReport(PageParts p)
    {
        var tabs=new TabControl{Height=UiTheme.Px(430)};foreach(var (name,key) in new[]{("Thống kê","groupsGrid"),("Danh sách đã lọc","readersGrid"),("Nhật ký độc giả","activityGrid")}){var tab=new TabPage(name){AutoScroll=true};var view=Ui.Grid(p.Get<Control>(key),300);view.Dock=DockStyle.Top;tab.Controls.Add(view);tabs.TabPages.Add(tab);}
        p.Page("",Ui.Stack(new UiColumns(p.Field("typeBox","Đối tượng"),p.Field("facultyBox","Khoa")),p.Field("majorBox","Ngành đào tạo"),new UiColumns(p.Field("fromPicker","Nhật ký từ"),p.Field("toPicker","Nhật ký đến")),p.Actions("Tạo báo cáo","Xuất CSV"),p.Text("summaryLabel",50),Ui.Card("Độc giả theo đối tượng",tabs)),"");
    }
    private static void Administration(PageParts p)
    {
        // These actions remain inside their section editors, not in the page's spare-action row.
        foreach (var title in new[] { "Thêm khoảng ngày", "Xóa ngày đã chọn", "Tải lại lịch", "Áp dụng Thứ 2 cho T3–T6" }) p.Take(title);
        p.Take("Lưu giờ mở cửa", primary: true);
        p.Take("Lưu quy tắc mượn", primary: true);
        var saveCalendar = p.Take("Lưu cấu hình", primary: true);
        if(p.Form.WorkspaceRoute=="audit")
            p.Page("",Ui.Stack(new UiColumns(p.Field("fromPicker","Từ ngày"),p.Field("toPicker","Đến ngày")),p.Actions("Tìm kiếm"),Ui.Card("Nhật ký thao tác",p.Grid("auditGrid",380))),"");
        else
        {
            p.Take("Tìm kiếm"); // The audit action belongs to the dedicated audit route.
            p.Get<TextBox>("configurationText").Font=UiTheme.Font(14);
            var tabs=new TabControl{Name="settingsTabs",Height=UiTheme.Px(560)};
            var hoursTab=new TabPage("Giờ mở/đóng cửa"){AutoScroll=true,BackColor=UiTheme.Canvas,Padding=UiTheme.Insets(10)};
            var holidayTab=new TabPage("Ngày lễ/tết"){AutoScroll=true,BackColor=UiTheme.Canvas,Padding=UiTheme.Insets(10)};
            var rulesTab=new TabPage("Quy tắc mượn"){AutoScroll=true,BackColor=UiTheme.Canvas,Padding=UiTheme.Insets(10)};

            var hoursCard=Ui.Card("Giờ mở cửa và đóng cửa trong tuần",p.Get<Control>("openingHoursContent"));
            hoursCard.Dock=DockStyle.Top;
            hoursTab.Controls.Add(hoursCard);

            var holidayCard=Ui.Card("Ngày lễ/Tết miễn phạt",p.Get<Control>("holidayContent"));
            holidayCard.Dock=DockStyle.Top;
            holidayTab.Controls.Add(holidayCard);

            var rulesStack=Ui.Stack(
                Ui.Card("Quy tắc mượn và xử lý vi phạm",p.Get<Control>("borrowRulesContent")),
                Ui.Card("Cần thư viện xác nhận",Ui.Grid(p.Get<Control>("pendingList"),170)));
            rulesStack.Dock=DockStyle.Top;
            rulesTab.Controls.Add(rulesStack);

            tabs.TabPages.AddRange([hoursTab,holidayTab,rulesTab]);
            void SyncFooter()
            {
                var onHoliday=tabs.SelectedIndex==1;
                saveCalendar.Visible=onHoliday;
                if(saveCalendar.Parent is Control footer)footer.Visible=onHoliday;
            }
            tabs.SelectedIndexChanged+=(_,_)=>SyncFooter();
            p.Page("",tabs,"",saveCalendar);
            SyncFooter();
        }
    }
    private static void Backup(PageParts p)=>p.Page("",Ui.Stack(Ui.Card("Bản sao lưu",Ui.Stack(p.Text("summary",70),Ui.Grid(p.Get<Control>("backupsList"),300),p.Actions("Tải danh sách"))),Ui.Note("Phục hồi ảnh hưởng dữ liệu đang dùng. Máy chủ tạo bản sao an toàn, chặn ghi và yêu cầu đăng nhập lại sau khi hoàn tất.","warn")),"",p.Button("createButton","Tạo bản sao mới",true),p.Button("restoreButton","Phục hồi bản đã chọn"));
    private static void CatalogList(PageParts p)
    {
        var title=p.Form is CopyForm?"Danh sách bản sách":p.Form is LocationForm?"Vị trí lưu trữ":"Danh mục đầu tài liệu";
        Button search=p.Take("Tìm kiếm","Tìm kiếm"),add=p.Take("Thêm mới",p.Form is CopyForm?"Thêm bản sách":p.Form is LocationForm?"Thêm dãy / ngăn":"Thêm đầu tài liệu",true),edit=p.Take("Xem / sửa","Xem / sửa");
        var readOnly=!add.Enabled;
        Control header=readOnly
            ? new UiInputRow(p.Field("query",p.Form is CopyForm?"Số ĐKCB / nhan đề":"Tìm mã hoặc tên"),search)
            : Ui.Stack(p.Field("query",p.Form is CopyForm?"Số ĐKCB / nhan đề":"Tìm mã hoặc tên"),Ui.Actions(search,add,edit));
        p.Page("",Ui.Stack(header,Ui.Card(title,Ui.Stack(p.Grid("Grid",350),p.Text("status",32)))),"");
    }
    private static void Projects(PageParts p,ProjectForm form)
    {
        Button search=p.Take("Tìm kiếm","Tìm kiếm",true),edit=p.Take("Xem / sửa đề tài","Xem / sửa đề tài"),addNew=p.Take("Nhập đề tài mới","Nhập đề tài mới");
        Button choose=p.Take("Chọn đồ án/luận văn","Chọn đầu tài liệu"),save=p.Take("Lưu hồ sơ","Lưu hồ sơ đề tài",true);
        var stepIndicator=Ui.Label("",14,true,42);
        stepIndicator.Padding=new Padding(UiTheme.Px(14),UiTheme.Px(8),UiTheme.Px(14),UiTheme.Px(8));
        stepIndicator.BackColor=Color.FromArgb(248,245,243);
        stepIndicator.ForeColor=UiTheme.Primary;

        var titleInfo=p.Text("titleSummary",26);
        titleInfo.ForeColor=UiTheme.Muted;

        var card1=Ui.Card("Hồ sơ đề tài",Ui.Stack(new UiColumns(p.Field("newTitleName","Tên đồ án / luận văn *"),p.Field("newTitleType","Loại tài liệu *")),Ui.Actions(choose,p.Take("Tải lại","Tải lại")),titleInfo,new UiColumns(p.Field("major","Ngành đào tạo *"),p.Field("course","Khóa học *"))),step:1);
        var card2=Ui.Card("Thành viên và hướng dẫn",Ui.Stack(p.Actions("Thêm sinh viên","Thêm hướng dẫn","Bỏ thành viên"),p.Grid("members",240)),step:2);
        var card3=Ui.Card("Tệp PDF & Lưu hồ sơ",Ui.Stack(Ui.Grid(p.Get<Control>("files"),170),p.Actions("Thêm PDF","Tải/mở PDF"),Ui.Note("Đính kèm tệp PDF đồ án/luận văn (tối đa 20 MiB/tệp, tùy chọn), sau đó bấm 'Lưu hồ sơ đề tài' để lưu toàn bộ thông tin.")),step:3);

        var wizardBody=Ui.Stack(stepIndicator,card1,card2,card3);
        var lookupCard=Ui.Card("Danh sách đồ án và luận văn",Ui.Stack(
            new UiInputRow(p.Field("searchQuery","Tìm theo tên, ngành, khóa, sinh viên hoặc giảng viên"),search),
            Ui.Actions(edit,addNew),
            p.Grid("projectList",290)));

        var tabs=new TabControl{Name="projectsTabs",Height=UiTheme.Px(540)};
        var lookupTab=new TabPage("Tra cứu đồ án / luận văn"){AutoScroll=true,BackColor=UiTheme.Canvas,Padding=UiTheme.Insets(10)};
        var entryTab=new TabPage("Nhập đồ án / luận văn"){AutoScroll=true,BackColor=UiTheme.Canvas,Padding=UiTheme.Insets(10)};
        lookupCard.Dock=DockStyle.Top;
        wizardBody.Dock=DockStyle.Top;
        lookupTab.Controls.Add(lookupCard);
        entryTab.Controls.Add(wizardBody);
        tabs.TabPages.AddRange([lookupTab,entryTab]);

        Button cancel=null!,back=null!,next=null!;
        void SyncFooter()
        {
            var onEntry=tabs.SelectedIndex==1;
            cancel.Visible=onEntry;
            back.Visible=onEntry&&form.UiStep>1;
            next.Visible=onEntry&&form.UiStep<3;
            save.Visible=onEntry&&form.UiStep==3;
        }
        void ApplyStep(int step)
        {
            form.SetWizardStep(step);
            stepIndicator.Text=step switch
            {
                1=>"Bước 1 / 3 · Hồ sơ đề tài   →   Bước 2: Thành viên   →   Bước 3: Tệp PDF & Lưu",
                2=>"Bước 1: Hồ sơ đề tài   →   Bước 2 / 3 · Thành viên & hướng dẫn   →   Bước 3: Tệp PDF & Lưu",
                _=>"Bước 1: Hồ sơ đề tài   →   Bước 2: Thành viên   →   Bước 3 / 3 · Tệp PDF & Lưu"
            };
            card1.Visible=step==1;
            card2.Visible=step==2;
            card3.Visible=step==3;
            wizardBody.PerformLayout();
            SyncFooter();
        }
        cancel=Ui.Button("Hủy",()=>
        {
            if(form.HasUnsavedChanges()&&UiDialog.Show(form,"Hủy các thay đổi đang nhập và quay về danh sách?","Đồ án và luận văn",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            form.ClearEntryFromUi();
            ApplyStep(1);
            tabs.SelectedIndex=0;
        });
        cancel.Name="projectCancelButton";
        back=Ui.Button("Quay lại",()=>ApplyStep(form.UiStep-1));
        back.Name="projectBackButton";
        next=Ui.Button("Tiếp tục",()=>
        {
            if(form.ValidateStep(form.UiStep) is { } error)
            {
                UiDialog.Show(form,error,"Đồ án và luận văn",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                return;
            }
            ApplyStep(form.UiStep+1);
        },true);
        next.Name="projectNextButton";
        save.Name="projectSaveButton";

        tabs.SelectedIndexChanged+=(_,_)=>SyncFooter();
        ApplyStep(1);
        form.CompletedReset+=()=>ApplyStep(1);
        form.OpenEditorRequested+=()=>{ApplyStep(1);tabs.SelectedIndex=1;};
        p.Page("",tabs,"",cancel,back,next,save);
    }
    private static void Inventory(PageParts p,StocktakeForm form)
    {
        Label locationLabel=Ui.Label("Toàn bộ kho",14);
        var stepIndicator=Ui.Label("",14,true,42);
        stepIndicator.Padding=new Padding(UiTheme.Px(14),UiTheme.Px(8),UiTheme.Px(14),UiTheme.Px(8));
        stepIndicator.BackColor=Color.FromArgb(248,245,243);
        stepIndicator.ForeColor=UiTheme.Primary;

        var roundSummary=Ui.Label("",14,true,40);
        roundSummary.Padding=new Padding(UiTheme.Px(14),UiTheme.Px(6),UiTheme.Px(14),UiTheme.Px(6));
        roundSummary.BackColor=Color.FromArgb(234,245,237);
        roundSummary.ForeColor=UiTheme.Success;

        Button choose=p.Take("Chọn vị trí","Chọn dãy / ngăn"),all=p.Take("Toàn kho","Toàn bộ kho"),create=p.Take("Lập danh sách","Lập danh sách dự kiến",true);
        Button reload=p.Take("Tải đợt","Tải lại danh sách");
        Button begin=p.Take("Bắt đầu kiểm","Bắt đầu kiểm",true),cancel=p.Take("Hủy đợt","Hủy đợt kiểm kê");UiTheme.DangerButton(cancel);
        Button actual=p.Take("Đổi vị trí thực tế","Đổi vị trí thực tế");
        Button scan=p.Take("Ghi nhận quét","Ghi nhận đã thấy",true),close=p.Take("Chốt kiểm kê","Chốt đợt kiểm kê",true),export=p.Take("Xuất toàn bộ đợt","Xuất kết quả CSV");

        var createCard=Ui.Card("Tạo đợt kiểm kê mới",Ui.Stack(
            new UiColumns(p.Field("name","Tên đợt kiểm kê *"),Ui.Field("Phạm vi vị trí",locationLabel)),
            Ui.Actions(choose,all,create),
            Ui.Note("Lập danh sách chụp vị trí dự kiến; loại sách đang mượn và đã thanh lý. Sách hư hỏng vẫn có thể thuộc danh sách.")),step:1);
        var roundsCard=Ui.Card("Hoặc chọn đợt kiểm kê đã có",Ui.Stack(
            Ui.Actions(reload),
            p.Grid("rounds",190)));
        var step1Panel=Ui.Stack(createCard,roundsCard);

        var step2Card=Ui.Card("Chuẩn bị & bắt đầu kiểm kê",Ui.Stack(
            Ui.Note("Kiểm tra danh sách bản sách dự kiến bên dưới. Cần bấm 'Bắt đầu kiểm' để mở phiên quét thực tế trước khi chuyển sang bước Đối chiếu.","warn")),step:2);

        var step3Card=Ui.Card("Đối chiếu tại kho",Ui.Stack(
            new UiColumns(p.Field("barcode","Mã ĐKCB *"),p.Field("actualLocation","Vị trí thực tế *")),
            p.Text("damaged",30),
            Ui.Actions(actual,scan)),step:3);

        var detailsCard=Ui.Card("Danh sách bản sách trong đợt",p.Grid("details",280));
        var step4Note=Ui.Note("Chốt ghi thiếu cho bản chưa kiểm, không tự đổi trạng thái bản sách thành mất. Có bản chưa kiểm phát sinh khoản mượn: chờ trả để kiểm hoặc hủy đợt. Đợt đã chốt/hủy chỉ có thể xuất CSV.","warn");

        var wizardBody=Ui.Stack(stepIndicator,roundSummary,step1Panel,step2Card,step3Card,detailsCard,step4Note);

        Button back=null!,next=null!;
        void SyncState()
        {
            var loc=form.UiLocation;
            locationLabel.Text=loc is null?"Toàn bộ kho":$"Dãy {loc.DayKe} · Ngăn {loc.Ngan}";
            roundSummary.Text=form.BuildRoundSummaryText();
        }
        void SyncFooter()
        {
            var step=form.UiStep;
            var isOngoing=form.UiRoundState=="DANG_KIEM";
            var isPlanned=form.UiRoundState=="DU_KIEN";
            back.Text=(step==3||(step==4&&!isOngoing))?"Về danh sách đợt":"Quay lại";
            back.Visible=step>1;
            next.Visible=step is 1 or 3;
            begin.Visible=step==2&&isPlanned;
            cancel.Visible=(step==2&&isPlanned)||(step==4&&isOngoing);
            export.Visible=step==4;
            close.Visible=step==4&&isOngoing;
        }
        void ApplyStep(int step)
        {
            form.SetWizardStep(step);
            stepIndicator.Text=step switch
            {
                1=>"Bước 1 / 4 · Chọn hoặc lập đợt   →   Bước 2: Bắt đầu kiểm   →   Bước 3: Đối chiếu   →   Bước 4: Chốt / xuất",
                2=>"Bước 1: Chọn / lập đợt   →   Bước 2 / 4 · Bắt đầu kiểm   →   Bước 3: Đối chiếu   →   Bước 4: Chốt / xuất",
                3=>"Bước 1: Chọn / lập đợt   →   Bước 2: Bắt đầu kiểm   →   Bước 3 / 4 · Đối chiếu tại kho   →   Bước 4: Chốt / xuất",
                _=>"Bước 1: Chọn / lập đợt   →   Bước 2: Bắt đầu kiểm   →   Bước 3: Đối chiếu   →   Bước 4 / 4 · Chốt / xuất kết quả"
            };
            roundSummary.Visible=step>1;
            step1Panel.Visible=step==1;
            step2Card.Visible=step==2;
            step3Card.Visible=step==3;
            detailsCard.Visible=step>1;
            step4Note.Visible=step==4;
            SyncState();
            SyncFooter();
            wizardBody.PerformLayout();
            wizardBody.Parent?.PerformLayout();
        }

        back=Ui.Button("Quay lại",()=>
        {
            if(form.UiStep==4&&form.UiRoundState=="DANG_KIEM")ApplyStep(3);
            else ApplyStep(1);
        });
        back.Name="stocktakeBackButton";
        next=Ui.AsyncButton("Tiếp tục",async()=>
        {
            if(form.UiStep==1)await form.OpenSelectedRoundFromUiAsync();
            else if(form.UiStep==3)ApplyStep(4);
        },true);
        next.Name="stocktakeNextButton";

        form.LocationStateChanged+=()=>{SyncState();if(form.UiStep>1)SyncFooter();};
        form.StepChangeRequested+=ApplyStep;
        ApplyStep(1);
        p.Page("",wizardBody,"",back,cancel,export,begin,next,close);
    }
    private static void Disposal(PageParts p)
    {
        Button search=p.Take("Tải danh sách","Tìm kiếm"),propose=p.Take("Biên mục · Đề nghị","Lập đề nghị thanh lý",true),approve=p.Take("Quản lý · Duyệt/chốt","Duyệt/chốt thanh lý",true),reject=p.Take("Quản lý · Từ chối","Từ chối đề nghị");UiTheme.DangerButton(reject);
        propose.Visible=p.Role=="BIEN_MUC";approve.Visible=reject.Visible=p.Role=="QUAN_LY_THU_VIEN";
        var proposeRow=Ui.Actions(propose);proposeRow.Visible=p.Role=="BIEN_MUC";
        var footerButtons=p.Role=="QUAN_LY_THU_VIEN"?new[]{reject,approve}:Array.Empty<Button>();
        p.Page("",Ui.Stack(Ui.Card("Đề nghị thanh lý",Ui.Stack(new UiInputRow(p.Field("search","Mã ĐKCB / lý do"),search),proposeRow,p.Grid("grid",350))),Ui.Note("Không thanh lý bản đang mượn hoặc đã thanh lý. Nếu liên kết kiểm kê, bản sách phải thuộc đợt đã hoàn tất.","warn")),"",footerButtons);
    }
    private static void StockReport(PageParts p)=>p.Page("",Ui.Stack(new UiColumns(p.Field("from","Ngày nhập từ (tùy chọn)"),p.Field("to","Ngày nhập đến (tùy chọn)")),new UiColumns(p.Field("type","Loại tài liệu"),p.Field("ddc","Mã DDC")),p.Actions("Lập báo cáo","Xuất CSV","Báo cáo kiểm kê"),Ui.Card("Tài liệu và số bản",p.Grid("grid",350))),"");
    private static void Labels(PageParts p)
    {
        var form=(LabelForm)p.Form;
        var grid=p.Get<DataGridView>("grid");
        var preview=new Panel{Name="labelPreview",Height=UiTheme.Px(230),BackColor=Color.White};
        preview.Paint+=(_,e)=>
        {
            var copy=(grid.CurrentRow?.DataBoundItem as CopyItem)??form.PreviewCopy;
            if(copy is not null){try{LabelRenderer.Draw(e.Graphics,copy,new(15,20,Math.Max(200,preview.Width-30),145));}catch(InvalidOperationException ex){TextRenderer.DrawText(e.Graphics,ex.Message,UiTheme.Font(),preview.ClientRectangle,UiTheme.Primary);}}
            else TextRenderer.DrawText(e.Graphics,"Chọn bản sách để xem nhãn",UiTheme.Font(),preview.ClientRectangle,UiTheme.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        };
        grid.SelectionChanged+=(_,_)=>preview.Invalidate();
        grid.CurrentCellChanged+=(_,_)=>preview.Invalidate();
        form.PreviewChanged+=()=>preview.Invalidate();
        preview.Resize+=(_,_)=>preview.Invalidate();
        p.Page("",new UiColumns(Ui.Card("Chọn bản sách",Ui.Stack(p.Actions("Thêm bản sách","Bỏ dòng"),p.Grid("grid",330))),Ui.Card("Xem trước nhãn",Ui.Stack(preview,Ui.Note("Nhãn Code 128 dùng trực tiếp Số ĐKCB (1–40 ký tự ASCII). Kiểm tra bằng máy quét khi nghiệm thu.")))){FirstFraction=.6f},"",p.Take("Xem trước/in","Xem bản in",true));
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
    public Button Button(string key,string title,bool primary=false){var button=Get<Button>(key);used.Add(button);button.UseMnemonic=false;button.Text=title;if(primary)UiTheme.PrimaryButton(button);return button;}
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
    private readonly Label name=Ui.Label("Chưa chọn độc giả",17,true),code=Ui.Label("Nhập mã trường rồi nhấn Tìm kiếm",12),active=Ui.Label("—",14,true),days=Ui.Label("—",14,true),permission=Ui.Label("—",14,true),debt=Ui.Label("—",14,true),message=Ui.Label("",13);
    private readonly Label[] factLabels=[Ui.Label("Đang mượn",11),Ui.Label("Thời hạn mượn",11),Ui.Label("Quyền mượn",11),Ui.Label("Khoản chưa thanh toán",11)];
    public BorrowIdentity(BorrowForm source,Label notification)
    {
        this.source=source;Height=UiTheme.Px(265);BackColor=Color.White;Controls.AddRange([name,code,active,days,permission,debt,message]);Controls.AddRange(factLabels);foreach(var label in factLabels)label.ForeColor=UiTheme.Muted;
        notification.TextChanged+=(_,_)=>UpdateIdentity();
        source.UiStateChanged+=UpdateIdentity;
        UpdateIdentity();
    }
    private void UpdateIdentity()
    {
        var r=source.UiReader;name.Text=r?.FullName??"Chưa chọn độc giả";code.Text=r is null?"Nhập hoặc quét mã trường rồi nhấn Enter.":$"{r.ReaderCode} · {UiText.Display(r.ReaderType)}";
        active.Text=r is null?"—":r.ActiveReservationCount>0?$"{r.ActiveBorrowCount} mượn · {r.ActiveReservationCount} đặt trước / {r.MaxBorrowLimit}":$"{r.ActiveBorrowCount} / {r.MaxBorrowLimit} nhan đề";
        days.Text=r is null?"—":source.UiDurationLabel(r);permission.Text=r is null?"—":r.CanBorrow?"Được phép mượn":"Đang bị khóa";debt.Text=r is null?"—":$"{r.UnpaidFineTotal:N0} đ";
        bool showAlert=false;
        if(r is not null && (!r.CanBorrow||r.ProfileStatus!="HOAT_DONG")){showAlert=true;message.Text=string.IsNullOrWhiteSpace(r.LockReason)?"Quyền mượn đang bị khóa hoặc hồ sơ ngừng hoạt động; không thể lập phiếu mượn.":$"Quyền mượn đang bị khóa: {r.LockReason}";message.BackColor=Color.FromArgb(253,237,237);message.ForeColor=UiTheme.Primary;}
        else if(r is not null && (r.UnpaidFineTotal>0||r.OverdueCount>0)){showAlert=true;message.Text="Cần xử lý quá hạn / khoản phạt trước khi mượn tiếp.";message.BackColor=Color.FromArgb(253,237,237);message.ForeColor=UiTheme.Primary;}
        else if(r is not null && (r.ActiveBorrowCount+r.ActiveReservationCount>=r.MaxBorrowLimit)){showAlert=true;message.Text="Độc giả đã đạt hạn mức tối đa (đặt trước cũng tính 1 lần mượn).";message.BackColor=Color.FromArgb(255,245,220);message.ForeColor=UiTheme.Warning;}
        message.Visible=showAlert;
        message.Padding=new Padding(10);
        int targetHeight=UiTheme.Px(showAlert?265:195);
        if(Height!=targetHeight){Height=targetHeight;Parent?.PerformLayout();}
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);var half=(Width-UiTheme.Px(12))/2;name.SetBounds(0,UiTheme.Px(10),Width,UiTheme.Px(26));code.SetBounds(0,UiTheme.Px(39),Width,UiTheme.Px(35));active.SetBounds(0,UiTheme.Px(96),half,UiTheme.Px(30));days.SetBounds(half+UiTheme.Px(12),UiTheme.Px(96),half,UiTheme.Px(30));permission.SetBounds(0,UiTheme.Px(154),half,UiTheme.Px(36));debt.SetBounds(half+UiTheme.Px(12),UiTheme.Px(154),half,UiTheme.Px(36));message.SetBounds(0,UiTheme.Px(203),Width,UiTheme.Px(62));
        for(int i=0;i<factLabels.Length;i++)factLabels[i].SetBounds(i%2==0?0:half+UiTheme.Px(12),UiTheme.Px(i<2?77:134),half,UiTheme.Px(20));
    }
}
