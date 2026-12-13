using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text.Json;
using ThuVienDAU.Catalog;
using ThuVienDAU.Circulation;
using ThuVienDAU.Circulation.LT01;
using ThuVienDAU.Forms;
using ThuVienDAU.Models;
using ThuVienDAU.Presentation;
using ThuVienDAU.Protocol;
using ThuVienDAU.Services;

// These fixtures run only in this test executable, never in the production client.
internal static class UiSmoke
{
    internal static void Run(string output)
    {
        using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        var port=((IPEndPoint)listener.LocalEndpoint).Port;
        var config=Path.Combine(AppContext.BaseDirectory,"appsettings.local.json");
        var original=File.Exists(config)?File.ReadAllBytes(config):null;
        var requests=new ConcurrentQueue<TcpRequest>();
        var marcData=new MarcItem(101,"00000nam a2200000   4500",MarcEditorCodec.Encode(new[]{
            new MarcLine{Nhom=1,NhanTruong="008",MaTruongCon="",ChiThi1=" ",ChiThi2=" ",NoiDung=new string(' ',40)},
            new MarcLine{Nhom=2,NhanTruong="245",NoiDung="Nhan đề cũ"},
            new MarcLine{Nhom=3,NhanTruong="650",ChiThi1=" ",ChiThi2="0",NoiDung="Chủ đề A"},
            new MarcLine{Nhom=4,NhanTruong="650",ChiThi1=" ",ChiThi2="0",NoiDung="Chủ đề B"}
        }),1,PhienBanHoSo:1);
        using var cancellation=new CancellationTokenSource();
        var fixture=Task.Run(async()=>
        {
            try
            {
                while(!cancellation.IsCancellationRequested)
                {
                    using var connection=await listener.AcceptTcpClientAsync(cancellation.Token);
                    var stream=connection.GetStream();var request=await TcpProtocol.ReadAsync<TcpRequest>(stream,cancellation.Token);
                    requests.Enqueue(request);Console.WriteLine("FIXTURE "+request.Command);
                    if(request.SessionToken!="ui-fixture-session")throw new Exception("Unexpected session sent by native UI");
                    var payload=request.Payload!.Value;
                    object data=request.Command switch
                    {
                        "TV3_READER_LOOKUP"=>new BorrowReaderLookup{ReaderId=7,ReaderCode="TEST-SV-007",FullName="Độc giả minh họa",ReaderType="SINH_VIEN",ProfileStatus="HOAT_DONG",CanBorrow=true,MaxBorrowLimit=2,LoanDays=10},
                        "TV3_RESERVE_LIST"=>Array.Empty<StudyReservationItem>(),
                        "TV3_COPY_LOOKUP"=>new BorrowCopyLookup{CopyId=payload.GetProperty("keyword").GetString()=="TEST-01"?21:22,TitleId=payload.GetProperty("keyword").GetString()=="TEST-01"?101:102,Barcode=payload.GetProperty("keyword").GetString()!,RegistrationNumber="DKCB-TEST",TitleName="Tài liệu kiểm thử",Status="SAN_SANG",Condition="TOT",LocationText="A / 01",AvailableCopyCount=1},
                        "TV3_BORROW"=>new{LoanId=77,ReaderId=7,ReaderCode="TEST-SV-007",ReaderName="Độc giả minh họa",BorrowedAt=DateTime.Today,Items=new[]{new{DetailId=1,Barcode="TEST-02",RegistrationNumber="DKCB-TEST",TitleName="Tài liệu kiểm thử",DueDate=DateTime.Today.AddDays(10)}}},
                        "TV3_RECEIPT"=>new{Title="Phiếu mượn kiểm thử",Lines=new[]{"DỮ LIỆU GIẢ LẬP KIỂM THỬ UI","Phiếu 77 — TEST-02"}},
                        "TV2_DDC_LIST"=>new[]{new DdcItem("700",null,"Nghệ thuật","DDC23 tiếng Việt rút gọn",true,"Mục 700",null,Revision:"fixture-r1")},
                        "TV2_DDC_SAVE"=>payload.Deserialize<DdcItem>(TcpProtocol.Json)! with{Revision="fixture-r2"},
                        "TV2_MARC_GET"=>marcData,
                        "TV2_MARC_SAVE"=>marcData=payload.Deserialize<MarcItem>(TcpProtocol.Json)! with{PhienBan=2},
                        "TV2_MARC_CHECK"=>marcData=marcData with{TrangThai="DA_KIEM_TRA",PhienBan=3,PhienBanDauTaiLieu=marcData.PhienBanHoSo},
                        _=>throw new Exception("Unexpected fixture command: "+request.Command)
                    };
                    await TcpProtocol.WriteAsync(stream,new TcpResponse(TcpProtocol.Version,request.RequestId,true,JsonSerializer.SerializeToElement(data,TcpProtocol.Json)),cancellation.Token);
                }
            }
            catch(OperationCanceledException) when(cancellation.IsCancellationRequested){}
        });
        try
        {
            File.WriteAllText(config,JsonSerializer.Serialize(new{Server=new{Host="127.0.0.1",Port=port,TimeoutSeconds=3}}));
            var session=new SessionInfo("ui-fixture-session",1,null,"fixture","THU_THU","Thủ thư kiểm thử");
            var context=new SessionContext();context.Set(session);var transport=new TcpCommandClient();
            using var main=new MainForm(new AuthenticationService(transport),context);
            Exception? failure=null;
            main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-20000,-20000);
            main.Shown+=(_,_)=>
            {
                try
                {
                    main.Navigate("borrow");Application.DoEvents();
                    var borrow=(BorrowForm)main.Shell.ActivePage!;
            Field<TextBox>(borrow,"_txtReaderCode").Text="TEST-SV-007";Field<Button>(borrow,"_btnFindReader").PerformClick();
            Pump(()=>Field<TextBox>(borrow,"_txtBarcode").Enabled,fixture);
            foreach(var barcode in new[]{"TEST-01","TEST-02"})
            {
                var before=Field<DataGridView>(borrow,"_grid").Rows.Count;
                Console.WriteLine($"ADD {barcode} before={before} enabled={Field<Button>(borrow,"_btnAddCopy").Enabled} visible={Field<Button>(borrow,"_btnAddCopy").Visible}");
                Field<TextBox>(borrow,"_txtBarcode").Text=barcode;Field<Button>(borrow,"_btnAddCopy").PerformClick();
                Pump(()=>Field<DataGridView>(borrow,"_grid").Rows.Count==before+1 && Field<Button>(borrow,"_btnAddCopy").Enabled,fixture);
            }
            Program.Capture(main.Shell,Path.Combine(output,"borrow-fixture.png"));
            Program.Capture(main.Shell.Controls[1],Path.Combine(output,"menu.png"));
            var grid=Field<DataGridView>(borrow,"_grid");
            typeof(DataGridView).GetMethod("OnCellContentClick",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(grid,new object[]{new DataGridViewCellEventArgs(grid.Columns["UiRemove"]!.Index,0)});
            Require(grid.Rows.Count==1,"Native per-row remove link must update cart");
            var dialogs=new List<string>();
            using(var closer=new System.Windows.Forms.Timer{Interval=50})
            {
                closer.Tick+=(_,_)=>
                {
                    foreach(var form in Application.OpenForms.Cast<Form>().Where(f=>f.Modal).ToArray())
                    {
                        dialogs.Add(form.Text);
                        if(form is ReceiptPreviewForm || form.Text=="Thành công")form.DialogResult=DialogResult.OK;
                        else {form.DialogResult=DialogResult.Cancel;throw new Exception("Unexpected UI dialog: "+form.Text);}
                    }
                };closer.Start();
                Field<Button>(borrow,"_btnSubmit").PerformClick();
                Pump(()=>requests.Any(r=>r.Command=="TV3_RECEIPT") && !Field<TextBox>(borrow,"_txtBarcode").Enabled,fixture);
                var command=requests.Single(r=>r.Command=="TV3_BORROW").Payload!.Value;
                Require(command.GetProperty("readerId").GetInt32()==7 && command.GetProperty("copyIds").EnumerateArray().Select(v=>v.GetInt32()).SequenceEqual(new[]{22}),"Native submit payload must contain remaining copy only");
                Require(dialogs.Contains("Phiếu mượn kiểm thử")&&dialogs.Contains("Thành công"),"Receipt and success confirmation must be displayed");
                main.ShowLogin(session with { Role="BIEN_MUC", DisplayName="Biên mục kiểm thử" });
                main.Navigate("ddc");var ddc=(DdcForm)main.Shell.ActivePage!;
                Pump(()=>Field<TreeView>(ddc,"tree").Nodes.Count==1,fixture);
                var tree=Field<TreeView>(ddc,"tree");tree.SelectedNode=tree.Nodes[0];
                Field<TextBox>(ddc,"name").Text="Nghệ thuật — kiểm thử cập nhật";
                int okBeforeDdc=dialogs.Count(d=>d=="Thành công");
                var save=UiTheme.Descendants(ddc).OfType<Button>().Single(b=>b.Text=="Lưu mục phân loại");save.PerformClick();
                Pump(()=>Field<Label>(ddc,"status").Text.StartsWith("Đã lưu") && dialogs.Count(d=>d=="Thành công")>okBeforeDdc && ddc.Enabled,fixture);
                var ddcCommand=requests.Single(r=>r.Command=="TV2_DDC_SAVE").Payload!.Value;
                Require(ddcCommand.GetProperty("revision").GetString()=="fixture-r1"&&ddcCommand.GetProperty("daDoiChieu").GetBoolean()&&ddcCommand.GetProperty("viTriTraBanIn").GetString()=="Mục 700","DDC UI must retain revision and printed-source verification");
                Program.Capture(main.Shell,Path.Combine(output,"ddc-fixture.png"));
                main.Navigate("marc");var marc=(MarcForm)main.Shell.ActivePage!;
                typeof(MarcForm).GetField("title",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(marc,new TitleItem(101,"Nhan đề cũ","SACH","700","DA_DOI_CHIEU","Mục 700"));
                var load=(Task)typeof(MarcForm).GetMethod("LoadRecord",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(marc,null)!;
                Pump(()=>load.IsCompleted,fixture);load.GetAwaiter().GetResult();
                foreach(var (field,value) in new[]{("marc-245-a","Nhan đề mới"),("marc-264-b","Nhà xuất bản thử nghiệm")})
                {
                    var input=UiTheme.Descendants(marc).OfType<TextBox>().Single(t=>t.Name==field);input.Text=value;input.Modified=true;
                    typeof(Control).GetMethod("OnValidated",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(input,new object[]{EventArgs.Empty});
                }
                int okBeforeMarcSave=dialogs.Count(d=>d=="Thành công");
                UiTheme.Descendants(marc).OfType<Button>().Single(b=>b.Text=="Lưu nháp").PerformClick();
                Pump(()=>requests.Count(r=>r.Command=="TV2_MARC_GET")==2 && dialogs.Count(d=>d=="Thành công")>okBeforeMarcSave && marc.Enabled,fixture);
                int okBeforeMarcCheck=dialogs.Count(d=>d=="Thành công");
                UiTheme.Descendants(marc).OfType<Button>().Single(b=>b.Text=="Kiểm tra biểu ghi").PerformClick();
                Pump(()=>requests.Any(r=>r.Command=="TV2_MARC_CHECK") && requests.Count(r=>r.Command=="TV2_MARC_GET")==3 && dialogs.Count(d=>d=="Thành công")>okBeforeMarcCheck && marc.Enabled,fixture);
                Require(UiTheme.Descendants(marc).OfType<Label>().Any(l=>l.Text.Contains("ĐÃ KIỂM TRA & CHỐT")),"MARC screen must display checked status banner after Kiểm tra biểu ghi");
            }
            var saved=requests.Single(r=>r.Command=="TV2_MARC_SAVE").Payload!.Value.Deserialize<MarcItem>(TcpProtocol.Json)!;
            var savedRows=MarcEditorCodec.Decode(saved.Truong);
            Require(savedRows.First(r=>r.NhanTruong=="245").NoiDung=="Nhan đề mới","Common MARC title edit did not reach save");
            Require(savedRows.Single(r=>r.NhanTruong=="008").NoiDung==new string(' ',40)&&savedRows.Where(r=>r.NhanTruong=="650").Select(r=>r.NoiDung).SequenceEqual(new[]{"Chủ đề A","Chủ đề B"}),"Common MARC editing changed fixed spaces or repeated field order");
            Require(savedRows.Single(r=>r.NhanTruong=="264").ChiThi2=="1","New publication field requires indicator 2 = 1");
            Program.Capture(main.Shell,Path.Combine(output,"marc-fixture.png"));
            var checks=new[]{"PASS native find-reader and barcode buttons send real framed TCP requests","PASS native per-row remove and submit preserve remaining copy IDs","PASS receipt preview, success dialog and reset flow","PASS native DDC selection/save retains revision, source and printed verification","PASS native common MARC edit/save preserves fixed spaces, repeated fields and publication indicator"};
            File.WriteAllLines(Path.Combine(output,"kiem_tra_tuong_tac.txt"),new[]{"Native controls -> isolated loopback TCP fixture. All displayed readers/books/results are synthetic; no production DB is used."}.Concat(checks));foreach(var check in checks)Console.WriteLine(check);
                }
                catch(Exception ex){failure=ex;}
                finally{if(!main.IsDisposed)main.Close();}
            };
            Application.Run(main);
            if(failure is not null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
        finally
        {
            cancellation.Cancel();listener.Stop();
            try{fixture.GetAwaiter().GetResult();}
            finally{if(original is null)File.Delete(config);else File.WriteAllBytes(config,original);}
        }
    }
    private static T Field<T>(object owner,string name) where T:class => (T)owner.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(owner)!;
    private static void Require(bool condition,string message){if(!condition)throw new Exception(message);}
    private static void Pump(Func<bool> done,Task fixture)
    {
        var deadline=DateTime.UtcNow.AddSeconds(8);
        while(!done())
        {
            if(fixture.IsFaulted)fixture.GetAwaiter().GetResult();
            if(DateTime.UtcNow>deadline)throw new TimeoutException("Native interaction did not complete; open="+string.Join(",",Application.OpenForms.Cast<Form>().Select(f=>$"{f.Text}[{string.Join("|",UiTheme.Descendants(f).OfType<Label>().Select(l=>l.Text))}]")));
            Application.DoEvents();Thread.Sleep(10);
        }
        Application.DoEvents();
    }
}
