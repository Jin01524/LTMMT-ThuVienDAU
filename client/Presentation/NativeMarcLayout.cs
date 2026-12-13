using ThuVienDAU.Catalog;

namespace ThuVienDAU.Presentation;

public static partial class NativeLayouts
{
    private static void Marc(PageParts p,MarcForm form)
    {
        var simple=new Dictionary<(string Tag,string Sub),TextBox>();var syncing=false;
        TextBox Edit(string tag,string sub,int max=500)
        {
            var box=new TextBox{MaxLength=max,Name="marc-"+tag+"-"+sub};simple[(tag,sub)]=box;
            box.Validated+=(_,_)=>{if(!syncing&&box.Modified){var actualTag=tag=="264" && string.IsNullOrEmpty(form.UiValue(tag,sub)) && !string.IsNullOrEmpty(form.UiValue("260",sub))?"260":tag;form.UiSetValue(actualTag,sub,box.Text);box.Modified=false;}};return box;
        }
        TextBox title=Edit("245","a"),author=Edit("100","a"),isbn=Edit("020","a",40),publisher=Edit("264","b"),year=Edit("264","c",30),fixed008=Edit("008","",40);
        var ddc=new TextBox{ReadOnly=true};Button choose=p.Take("Chọn tài liệu","Chọn đầu tài liệu"),reload=p.Take("Tải lại","Tải lại"),template=p.Take("Mẫu cơ bản","Tạo mẫu thư mục"),importFile=p.Take("Nhập từ file","Nhập từ file (.mrc/.txt)");
        var advanced=new UiStack(new UiColumns(p.Field("leader","Leader (24 ký tự)"),Ui.Field("008 (40 ký tự)",fixed008)),p.Actions("Thêm dòng","Dòng lên","Dòng xuống"),p.Grid("grid",300),Ui.Note("Giữ thứ tự và lần xuất hiện của trường. Delete để xóa dòng; 082 chỉ thị 1 = 1 (rút gọn), $2 = 23. Cần điền 008 từ tài liệu thực tế.","warn"));
        var toggle=Ui.Button("Mở MARC21 nâng cao — trường, chỉ thị và trường con",()=>{advanced.Visible=!advanced.Visible;advanced.Parent?.PerformLayout();});
        void FlushBoxes()
        {
            if(syncing)return;
            foreach(var ((tag,sub),box) in simple)
            {
                if(!box.Modified)continue;
                var actualTag=tag=="264" && string.IsNullOrEmpty(form.UiValue(tag,sub)) && !string.IsNullOrEmpty(form.UiValue("260",sub))?"260":tag;
                form.UiSetValue(actualTag,sub,box.Text);
                box.Modified=false;
            }
        }
        form.FlushRequested+=FlushBoxes;
        var recordBanner=Ui.Label("",13,true,42);
        recordBanner.Padding=new Padding(UiTheme.Px(14),UiTheme.Px(8),UiTheme.Px(14),UiTheme.Px(8));
        // The editor retains all rows, repeats and fixed spaces; the common fields only edit their first matching subfield.
        void RefreshFields()
        {
            syncing=true;foreach(var ((tag,sub),box) in simple){box.Text=form.UiValue(tag,sub);if(tag=="264"&&string.IsNullOrEmpty(box.Text))box.Text=form.UiValue("260",sub);box.Modified=false;box.Enabled=form.UiHasRecord;}ddc.Text=form.UiDdc??"";
            recordBanner.Text=form.UiRecordSummary;
            recordBanner.BackColor=form.UiIsChecked?Color.FromArgb(234,245,237):form.UiHasRecord?Color.FromArgb(255,245,220):Color.FromArgb(248,245,243);
            recordBanner.ForeColor=form.UiIsChecked?UiTheme.Success:form.UiHasRecord?UiTheme.Warning:UiTheme.Muted;
            syncing=false;
        }
        p.Get<DataGridView>("grid").DataSourceChanged+=(_,_)=>RefreshFields();
        p.Get<DataGridView>("grid").CellEndEdit+=(_,_)=>RefreshFields();
        p.Get<Label>("Status").TextChanged+=(_,_)=>RefreshFields();
        RefreshFields();
        var common=Ui.Card("Thông tin thư mục thường dùng",Ui.Stack(Ui.Actions(choose,reload,template,importFile),recordBanner,new UiColumns(Ui.Field("Nhan đề (245$a) *",title),Ui.Field("Tác giả chính (100$a)",author)),new UiColumns(Ui.Field("ISBN (020$a)",isbn),Ui.Field("Nhà xuất bản (264$b / 260$b)",publisher)),new UiColumns(Ui.Field("Năm xuất bản (264$c / 260$c)",year),Ui.Field("DDC (082$a)",ddc)),Ui.Note("Bấm 'Kiểm tra biểu ghi' sẽ tự lưu và kiểm tra chuẩn MARC21, đồng bộ nhan đề về Đầu tài liệu và tính vào số liệu 'MARC đã kiểm' ở Báo cáo kho.")));
        advanced.Visible=false;
        p.Page("",Ui.Stack(common,Ui.Actions(toggle),advanced),"",p.Take("Lưu nháp","Lưu nháp"),p.Take("Kiểm tra/chốt","Kiểm tra biểu ghi",true));
    }
}
