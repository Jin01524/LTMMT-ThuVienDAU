using System.ComponentModel;
using System.Diagnostics;
namespace ThuVienDAU.Catalog;
public sealed partial class ProjectForm : WorkForm
{
    private readonly DataGridView members=Grid();
    private readonly DataGridView projectList=Grid();
    private readonly UiGridPager projectPager;
    private readonly TextBox searchQuery=new(){MaxLength=100,PlaceholderText="Tìm tên đồ án/luận văn, ngành, khóa, sinh viên hoặc GV hướng dẫn"};
    private readonly ListBox files=new(){Dock=DockStyle.Fill,DisplayMember=nameof(AttachmentItem.TenTep)};
    private readonly TextBox major=new(){PlaceholderText="Chọn ngành đào tạo"};
    private readonly TextBox course=new(){MaxLength=30,PlaceholderText="Chọn khóa học"};
    private readonly TextBox newTitleName=new(){MaxLength=500,PlaceholderText="Nhập tên đồ án / luận văn mới"};
    private readonly ComboBox newTitleType=new(){DropDownStyle=ComboBoxStyle.DropDownList};
    private readonly Label titleSummary=Ui.Label("Nhập tên đề tài mới hoặc bấm Chọn đầu tài liệu có sẵn",13,false,24);
    private readonly ContextMenuStrip majorMenu=new(){ShowImageMargin=false};
    private readonly ContextMenuStrip courseMenu=new(){ShowImageMargin=false};
    private MajorItem[]? cachedMajors;
    private string[]? cachedCourses;
    private ProjectItem? item;private string? majorCode;
    private string? selectedTitleName;
    private BindingList<ProjectMember> people=new();
    public int UiStep { get; private set; } = 1;
    internal event Action? CompletedReset;
    internal event Action? OpenEditorRequested;
    public ProjectForm(string session):base(session,"TL-05 · Đồ án, luận văn và PDF")
    {
        projectPager=UiGridPager.Attach(projectList,300);
        ConfigureProjectListGrid();
        newTitleType.Items.AddRange([new CatalogChoice("DO_AN","Đồ án"),new CatalogChoice("LUAN_VAN","Luận văn")]);
        newTitleType.SelectedIndex=0;
        var split=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1};split.RowStyles.Add(new RowStyle(SizeType.Percent,55));split.RowStyles.Add(new RowStyle(SizeType.Percent,45));members.Dock=DockStyle.Fill;split.Controls.Add(members,0,0);split.Controls.Add(files,0,1);Content.Controls.Add(split);
        Button("Tìm kiếm",()=>LoadProjectListAsync());
        Button("Xem / sửa đề tài",OpenSelectedProjectAsync);
        Button("Nhập đề tài mới",()=>
        {
            ClearEditorFields();
            Status.Text="Chọn đầu tài liệu và nhập thông tin ở Bước 1.";
            OpenEditorRequested?.Invoke();
            return Task.CompletedTask;
        });
        searchQuery.KeyDown+=async(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await Run(()=>LoadProjectListAsync());}};
        projectList.CellDoubleClick+=async(_,e)=>{if(e.RowIndex>=0)await Run(OpenSelectedProjectAsync);};
        Button("Chọn đồ án/luận văn",async()=>{var title=ChooseTitle();if(title is not null)await LoadProjectAsync(title.IdDauTaiLieu,title.NhanDe);});
        Bar.Controls.Add(major);Bar.Controls.Add(course);
        Ui.MakeDropdown(major,OpenMajorMenuAsync,Bar);
        Ui.MakeDropdown(course,OpenCourseMenuAsync,Bar);
        Button("Thêm sinh viên",()=>AddMember("THUC_HIEN"));Button("Thêm hướng dẫn",()=>AddMember("HUONG_DAN"));Button("Bỏ thành viên",()=>{if(members.CurrentRow?.DataBoundItem is ProjectMember m)people.Remove(m);return Task.CompletedTask;});
        Button("Lưu hồ sơ",async()=>
        {
            var saved=await SaveProjectCoreAsync();
            await LoadProjectListAsync(keepPage:true);
            UiDialog.Show(this,$"Đã lưu hồ sơ đề tài #{saved.IdDauTaiLieu} thành công.","Đồ án và luận văn",MessageBoxButtons.OK,MessageBoxIcon.Information);
            ResetProject(saved.IdDauTaiLieu);
        });
        Button("Tải lại",ReloadWithConfirmAsync);Button("Thêm PDF",Upload);Button("Tải/mở PDF",Download);
        Shown+=async(_,_)=>await Run(()=>LoadProjectListAsync());
        ConfigureRefresh(async()=>{await Run(()=>LoadProjectListAsync(keepPage:true));if(item is not null)await Run(Reload);},IsDirty);
        Content.Controls.Add(new Label{Dock=DockStyle.Bottom,Height=44,Text="Chọn hồ sơ SV/GV đã nhập từ trường. Tệp PDF tối đa 20 MiB/tệp, lưu ở server, truyền theo khối TCP.\nLưu hồ sơ trước khi thêm PDF; quyền tệp hiện dành cho Biên mục/Quản lý, chưa cung cấp cho độc giả."});
    }
    private void ConfigureProjectListGrid()
    {
        projectList.DataBindingComplete+=(_,_)=>
        {
            if(projectList.Columns["MaNganh"] is DataGridViewColumn codeCol)codeCol.Visible=false;
            var headers=new Dictionary<string,string>
            {
                ["IdDauTaiLieu"]="ID",["NhanDe"]="Tên đồ án / luận văn",["LoaiTaiLieu"]="Loại",
                ["TenNganh"]="Ngành đào tạo",["KhoaHoc"]="Khóa học",
                ["SinhVienThucHien"]="Sinh viên thực hiện",["NguoiHuongDan"]="Người hướng dẫn",["SoTep"]="Số PDF"
            };
            foreach(DataGridViewColumn col in projectList.Columns)
                if(headers.TryGetValue(col.DataPropertyName,out var text))col.HeaderText=text;
        };
        projectList.CellFormatting+=(_,e)=>
        {
            if(e.RowIndex<0||e.ColumnIndex<0||projectList.Rows[e.RowIndex].DataBoundItem is not ProjectSummaryItem row)return;
            var prop=projectList.Columns[e.ColumnIndex].DataPropertyName;
            if(prop=="LoaiTaiLieu"){e.Value=row.LoaiTaiLieu=="LUAN_VAN"?"Luận văn":"Đồ án";e.FormattingApplied=true;}
            else if(prop=="TenNganh"){e.Value=string.IsNullOrWhiteSpace(row.TenNganh)?(row.MaNganh??""):row.TenNganh;e.FormattingApplied=true;}
        };
    }
    private async Task LoadProjectListAsync(bool keepPage=false)
    {
        var all=new List<ProjectSummaryItem>();int off=0;
        while(all.Count<2000)
        {
            var chunk=await Api.CallAsync<ProjectSummaryItem[]>("TV2_PROJECT_LIST",new CatalogQuery(searchQuery.Text,off),Session);
            all.AddRange(chunk);
            if(chunk.Length<100)break;
            off+=100;
        }
        if(IsDisposed)return;
        projectPager.SetItems(all.ToArray(),resetPage:!keepPage);
        Status.Text=$"{all.Count} đồ án / luận văn · tối đa 5 dòng/trang";
    }
    private async Task OpenSelectedProjectAsync()
    {
        if(projectList.CurrentRow?.DataBoundItem is not ProjectSummaryItem selected)
            throw new InvalidOperationException("Chọn một đồ án hoặc luận văn trong danh sách trước.");
        await LoadProjectAsync(selected.IdDauTaiLieu,selected.NhanDe);
        OpenEditorRequested?.Invoke();
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){majorMenu.Dispose();courseMenu.Dispose();}
        base.Dispose(disposing);
    }
    internal string? ValidateStep(int step)
    {
        if(step==1)
        {
            if(item is null && string.IsNullOrWhiteSpace(newTitleName.Text))return "Nhập tên đồ án / luận văn mới hoặc bấm 'Chọn đầu tài liệu có sẵn' trước khi tiếp tục.";
            if(string.IsNullOrWhiteSpace(majorCode))return "Chọn ngành đào tạo trước khi tiếp tục.";
            if(string.IsNullOrWhiteSpace(course.Text))return "Chọn khóa học trước khi tiếp tục.";
        }
        else if(step==2)
        {
            if(people.Count==0)return "Thêm ít nhất một sinh viên hoặc người hướng dẫn trước khi tiếp tục.";
        }
        return null;
    }
    private string SelectedTitleTypeCode => (newTitleType.SelectedItem as CatalogChoice)?.Code ?? "DO_AN";
    private bool IsDirty()
        => item is null
            ? !string.IsNullOrWhiteSpace(newTitleName.Text)||!string.IsNullOrWhiteSpace(majorCode)||!string.IsNullOrWhiteSpace(course.Text)||people.Count>0
            : (majorCode!=item.MaNganh||course.Text!=(item.KhoaHoc??"")||!people.SequenceEqual(item.ThanhVien));
    internal bool HasUnsavedChanges() => IsDirty();
    internal void ClearEntryFromUi()
    {
        ClearEditorFields();
        Status.Text="Đã hủy thao tác nhập đề tài.";
    }
    internal void SetWizardStep(int step)
    {
        UiStep=Math.Clamp(step,1,3);
        if(UiStep==1&&!string.IsNullOrWhiteSpace(majorCode)&&string.IsNullOrWhiteSpace(major.Text))
            major.Text=cachedMajors?.FirstOrDefault(m=>m.MaNganh==majorCode)?.TenNganh??majorCode;
        else if(UiStep==2)
        {
            if(!ReferenceEquals(members.DataSource,people))members.DataSource=people;
            people.ResetBindings();
        }
        else if(UiStep==3&&item is not null)
        {
            files.DisplayMember=nameof(AttachmentItem.TenTep);
            files.DataSource=item.DanhSachTep;
        }
    }
    private async Task OpenMajorMenuAsync()
    {
        courseMenu.Close();
        if(majorMenu.Visible){majorMenu.Close();return;}
        if(cachedMajors is null)await Run(async()=>cachedMajors=await Api.CallAsync<MajorItem[]>("TV2_MAJOR_LIST",new CatalogQuery(),Session));
        if(cachedMajors is null||IsDisposed)return;
        majorMenu.Items.Clear();
        foreach(var m in cachedMajors)
        {
            var picked=m;
            var menuItem=new ToolStripMenuItem($"{picked.MaNganh} · {picked.TenNganh}"){Checked=picked.MaNganh==majorCode};
            menuItem.Click+=(_,_)=>{majorCode=picked.MaNganh;major.Text=picked.TenNganh;};
            majorMenu.Items.Add(menuItem);
        }
        if(majorMenu.Items.Count==0)majorMenu.Items.Add(new ToolStripMenuItem("Chưa có dữ liệu ngành đào tạo"){Enabled=false});
        Ui.ShowDropdownMenu(major,majorMenu);
    }
    private async Task OpenCourseMenuAsync()
    {
        majorMenu.Close();
        if(courseMenu.Visible){courseMenu.Close();return;}
        await Run(async()=>cachedCourses=await Api.CallAsync<string[]>("TV2_COURSE_LIST",new CatalogQuery(),Session));
        if(IsDisposed)return;
        courseMenu.Items.Clear();
        foreach(var (code,label) in BuildCourseOptions())
        {
            var picked=code;
            var menuItem=new ToolStripMenuItem(label){Checked=string.Equals(course.Text.Trim(),picked,StringComparison.OrdinalIgnoreCase)};
            menuItem.Click+=(_,_)=>course.Text=picked;
            courseMenu.Items.Add(menuItem);
        }
        if(courseMenu.Items.Count==0)courseMenu.Items.Add(new ToolStripMenuItem("Chưa có khóa học nào có sinh viên"){Enabled=false});
        Ui.ShowDropdownMenu(course,courseMenu);
    }
    private List<(string Code,string Label)> BuildCourseOptions()
    {
        var options=new List<(string Code,string Label)>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var student in people.Where(p=>p.VaiTro=="THUC_HIEN"))
        {
            var cohort=ThuVienDAU.Services.ReaderImportFileReader.DeriveCohortFromStudentId(student.MaDinhDanhTruong);
            if(cohort is not null&&seen.Add(cohort))
                options.Add((cohort,$"Khóa {cohort[1..]} ({cohort}) · từ MSSV {student.MaDinhDanhTruong}"));
        }
        if(cachedCourses is not null)
        {
            foreach(var raw in cachedCourses)
            {
                var code=raw.Trim();
                if(code.Length>0&&seen.Add(code))
                    options.Add((code,FormatCohortLabel(code)));
            }
        }
        return options;
    }
    private static string FormatCohortLabel(string code)
        =>code.Length>=3&&(code[0] is 'K' or 'k')&&code[1..].All(char.IsDigit)?$"Khóa {code[1..]} ({code.ToUpperInvariant()})":code;
    private void Require(){if(item is null)throw new InvalidOperationException("Chọn đồ án/luận văn trước.");}
    private void ClearEditorFields()
    {
        item=null;majorCode=null;selectedTitleName=null;
        newTitleName.Text="";newTitleName.ReadOnly=false;
        newTitleType.SelectedIndex=0;newTitleType.Enabled=true;
        major.Text="";course.Text="";
        titleSummary.Text="Nhập tên đề tài mới hoặc bấm Chọn đầu tài liệu có sẵn";
        people=new BindingList<ProjectMember>();members.DataSource=people;
        files.DataSource=null;
    }
    private void ResetProject(int savedId)
    {
        ClearEditorFields();
        Status.Text=$"Đã lưu hồ sơ đề tài #{savedId}. Chọn đầu tài liệu mới để tiếp tục.";
        CompletedReset?.Invoke();
    }
    private async Task LoadProjectAsync(int titleId,string? chosenTitleName=null)
    {
        var preserveUnsetFields=item is null||item.IdDauTaiLieu==titleId;
        var prevMajorCode=majorCode;
        var prevMajorText=major.Text;
        var prevCourse=course.Text;

        var loaded=await Api.CallAsync<ProjectItem>("TV2_PROJECT_GET",new TitleQuery(titleId),Session);
        cachedMajors??=await Api.CallAsync<MajorItem[]>("TV2_MAJOR_LIST",new CatalogQuery(),Session);
        if(chosenTitleName is not null)selectedTitleName=chosenTitleName;
        item=loaded;
        Display();

        if(preserveUnsetFields)
        {
            if(string.IsNullOrWhiteSpace(loaded.MaNganh)&&!string.IsNullOrWhiteSpace(prevMajorCode))
            {
                majorCode=prevMajorCode;
                major.Text=prevMajorText;
            }
            if(string.IsNullOrWhiteSpace(loaded.KhoaHoc)&&!string.IsNullOrWhiteSpace(prevCourse))
                course.Text=prevCourse;
        }
    }
    private void Display()
    {
        majorCode=item!.MaNganh;
        var majorName=cachedMajors?.FirstOrDefault(m=>m.MaNganh==majorCode)?.TenNganh;
        major.Text=string.IsNullOrWhiteSpace(majorCode)?"":(majorName??majorCode);
        course.Text=item.KhoaHoc??"";
        if(!string.IsNullOrWhiteSpace(item.NhanDe))selectedTitleName=item.NhanDe;
        if(!string.IsNullOrWhiteSpace(selectedTitleName))newTitleName.Text=selectedTitleName;
        if(!string.IsNullOrWhiteSpace(item.LoaiTaiLieu))
        {
            var match=newTitleType.Items.OfType<CatalogChoice>().FirstOrDefault(c=>c.Code==item.LoaiTaiLieu);
            if(match is not null)newTitleType.SelectedItem=match;
        }
        newTitleName.ReadOnly=true;newTitleType.Enabled=false;
        titleSummary.Text=string.IsNullOrWhiteSpace(selectedTitleName)?$"Đề tài #{item.IdDauTaiLieu}":$"Đề tài #{item.IdDauTaiLieu} · {selectedTitleName}";
        people=new(item.ThanhVien.ToList());members.DataSource=people;files.DataSource=item.DanhSachTep;
        Status.Text=$"Đề tài #{item.IdDauTaiLieu}, phiên {item.PhienBan}, {item.DanhSachTep.Length} tệp.";
    }
    private async Task<ProjectItem> SaveProjectCoreAsync()
    {
        var payload=item is null
            ? new ProjectItem(0,majorCode,course.Text,people.ToArray(),Array.Empty<AttachmentItem>(),0,newTitleName.Text.Trim(),SelectedTitleTypeCode)
            : item with{MaNganh=majorCode,KhoaHoc=course.Text,ThanhVien=people.ToArray()};
        var saved=await Api.CallAsync<ProjectItem>("TV2_PROJECT_SAVE",payload,Session);
        item=saved;
        if(!string.IsNullOrWhiteSpace(saved.NhanDe))selectedTitleName=saved.NhanDe;
        return saved;
    }
    private async Task Reload()=>await LoadProjectAsync(item!.IdDauTaiLieu);
    private async Task ReloadWithConfirmAsync()
    {
        Require();
        if(IsDirty()&&UiDialog.Show(this,"Hồ sơ đề tài đang có thông tin chưa lưu. Tải lại sẽ khôi phục theo dữ liệu máy chủ. Tiếp tục?","Tải lại đề tài",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        await Reload();
    }
    private Task AddMember(string role)
    {
        using var p=new CatalogPicker<ReaderReference>(Session,"TV2_READER_LIST","Chọn hồ sơ trường",("MaDinhDanhTruong","Mã trường"),("HoTen","Họ tên"),("LoaiDocGia","Đối tượng"));
        if(p.ShowDialog(this)==DialogResult.OK)
        {
            var reader=p.Selection!;var m=new ProjectMember(reader.IdDocGia,role,reader.HoTen,reader.MaDinhDanhTruong);
            if(!people.Any(x=>x.IdDocGia==m.IdDocGia&&x.VaiTro==m.VaiTro))people.Add(m);
            if(role=="THUC_HIEN"&&string.IsNullOrWhiteSpace(course.Text))
            {
                var cohort=ThuVienDAU.Services.ReaderImportFileReader.DeriveCohortFromStudentId(reader.MaDinhDanhTruong);
                if(cohort is not null)course.Text=cohort;
            }
        }
        return Task.CompletedTask;
    }
    private async Task Upload()
    {
        using var open=new OpenFileDialog{Filter="PDF|*.pdf"};if(open.ShowDialog(this)!=DialogResult.OK)return;
        var size=new FileInfo(open.FileName).Length;if(size is <5 or >20*1024*1024)throw new InvalidOperationException("PDF từ 5 byte đến 20 MiB.");
        if(item is null){await SaveProjectCoreAsync();Display();}
        var ticket=await Api.CallAsync<FileTicket>("TV2_FILE_BEGIN",new FileBegin(item!.IdDauTaiLieu,item.PhienBan,Path.GetFileName(open.FileName),(int)size),Session);
        await using var input=File.OpenRead(open.FileName);var buffer=new byte[192*1024];int count;
        while((count=await input.ReadAsync(buffer))>0){ticket=await Api.CallAsync<FileTicket>("TV2_FILE_CHUNK",new FileChunk(ticket.MaTep,ticket.ViTri,Convert.ToBase64String(buffer,0,count)),Session);Status.Text=$"Đang gửi {ticket.ViTri}/{size} byte";}
        var uploaded=await Api.CallAsync<ProjectItem>("TV2_FILE_FINISH",ticket,Session);
        item=item! with{DanhSachTep=uploaded.DanhSachTep,PhienBan=uploaded.PhienBan};
        files.DisplayMember=nameof(AttachmentItem.TenTep);
        files.DataSource=item.DanhSachTep;
        Status.Text=$"Đã tải lên PDF '{Path.GetFileName(open.FileName)}' ({item.DanhSachTep.Length} tệp). Bấm 'Lưu hồ sơ đề tài' để hoàn tất.";
        if(!IsDisposed)UiDialog.Show(this,$"Đã tải lên tệp PDF \"{Path.GetFileName(open.FileName)}\" thành công.\nBấm \"Lưu hồ sơ đề tài\" để hoàn tất lưu ngành, khóa và danh sách thành viên.","Thành công",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    private async Task Download()
    {
        Require();if(files.SelectedItem is not AttachmentItem attachment)throw new InvalidOperationException("Chọn PDF trong danh sách.");
        using var save=new SaveFileDialog{Filter="PDF|*.pdf",FileName=Path.GetFileName(attachment.TenTep)};if(save.ShowDialog(this)!=DialogResult.OK)return;
        var temp=save.FileName+"."+Guid.NewGuid().ToString("N")+".part";
        try
        {
            await using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))
            {
                int offset=0,total;do{var chunk=await Api.CallAsync<FileData>("TV2_FILE_READ",new FileRead(item!.IdDauTaiLieu,Path.GetFileNameWithoutExtension(attachment.DuongDan),offset),Session);var bytes=Convert.FromBase64String(chunk.DuLieu);if(bytes.Length==0)throw new InvalidDataException("Tệp thiếu dữ liệu.");await output.WriteAsync(bytes);offset+=bytes.Length;total=chunk.KichThuoc;}while(offset<total);
            }
            File.Move(temp,save.FileName,true);Status.Text="Đã tải PDF: "+save.FileName;
            if(UiDialog.Show(this,"Mở PDF vừa tải?","PDF",MessageBoxButtons.YesNo)==DialogResult.Yes)Process.Start(new ProcessStartInfo(save.FileName){UseShellExecute=true});
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
