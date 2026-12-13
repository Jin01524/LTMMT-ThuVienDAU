using System.Drawing.Printing;
using System.ComponentModel;
namespace ThuVienDAU.Catalog;
public sealed partial class LabelForm : WorkForm
{
    private readonly BindingList<CopyItem> copies=new();private readonly DataGridView grid=Grid();
    internal CopyItem? PreviewCopy { get; private set; }
    internal event Action? PreviewChanged;
    public LabelForm(string session):base(session,"TL-07 · In nhãn ĐKCB và nhãn gáy")
    {
        grid.DataSource=copies;
        grid.DataBindingComplete+=(_,_)=>
        {
            foreach(var hidden in new[]{"IdBanTaiLieu","IdDauTaiLieu","IdViTri","MaVach","Revision"}) if(grid.Columns[hidden] is DataGridViewColumn col)col.Visible=false;
            if(grid.Columns["SoDangKyCaBiet"] is DataGridViewColumn dkcbCol){dkcbCol.HeaderText="Số ĐKCB";dkcbCol.DisplayIndex=0;}
            if(grid.Columns["NhanDe"] is DataGridViewColumn titleCol){titleCol.HeaderText="Nhan đề";titleCol.DisplayIndex=1;}
        };
        grid.SelectionChanged+=(_,_)=>SyncPreviewFromGrid();
        grid.CurrentCellChanged+=(_,_)=>SyncPreviewFromGrid();
        Content.Controls.Add(grid);Button("Thêm bản sách",()=>{var copy=ChooseCopy();if(copy is not null){if(!copies.Any(x=>x.IdBanTaiLieu==copy.IdBanTaiLieu)){LabelRenderer.Encode(ResolveCode(copy));copies.Add(copy);}SelectAndPreview(copy);}return Task.CompletedTask;});
        ConfigureRefresh(()=>Run(async()=>
        {
            var selectedId=PreviewCopy?.IdBanTaiLieu;
            var fresh=new List<CopyItem>();
            foreach(var copy in copies)fresh.Add((await Api.CallAsync<CopyLookup>("TV2_COPY_LOOKUP",new BarcodeQuery(ResolveCode(copy)),Session)).BanSach);
            copies.RaiseListChangedEvents=false;
            try{copies.Clear();foreach(var copy in fresh)copies.Add(copy);}
            finally{copies.RaiseListChangedEvents=true;copies.ResetBindings();}
            SelectAndPreview(fresh.FirstOrDefault(x=>x.IdBanTaiLieu==selectedId)??fresh.FirstOrDefault());
        }));
        Button("Bỏ dòng",()=>{var target=(grid.CurrentRow?.DataBoundItem as CopyItem)??PreviewCopy;if(target is not null){copies.Remove(target);if(ReferenceEquals(PreviewCopy,target)||PreviewCopy?.IdBanTaiLieu==target.IdBanTaiLieu)SelectAndPreview(copies.FirstOrDefault());}return Task.CompletedTask;});
        Button("Xem trước/in",async()=>
        {
            if(copies.Count==0)throw new InvalidOperationException("Thêm bản sách cần in.");
            // Refresh server values before printing; selected data may have changed on another workstation.
            var fresh=new List<CopyItem>();foreach(var c in copies){var value=await Api.CallAsync<CopyLookup>("TV2_COPY_LOOKUP",new BarcodeQuery(ResolveCode(c)),Session);LabelRenderer.Encode(ResolveCode(value.BanSach));fresh.Add(value.BanSach);}
            try
            {
                using var doc=LabelRenderer.Document(fresh);
                using var preview=new PrintPreviewDialog{Document=doc,Width=1100,Height=800,UseAntiAlias=true};
                preview.ShowDialog(TopLevelControl??this);
            }
            catch(Exception ex) when(ex is InvalidPrinterException or System.ComponentModel.Win32Exception)
            {
                if(!IsDisposed)UiDialog.Show(this,"Không mở được hộp thoại xem trước / máy in.\n"+ex.Message,"In nhãn",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        });
        Content.Controls.Add(new Label{Dock=DockStyle.Bottom,Height=46,Text="Nhãn A4, 2 cột; mã Code 128 in từ Số ĐKCB và ký hiệu xếp giá. Không thay mã đã lưu.\nMã quá dài/không in được sẽ báo lỗi; kiểm xem trước rồi hiệu chỉnh máy in thực tế khi nghiệm thu thiết bị."});
    }
    private static string ResolveCode(CopyItem copy)=>string.IsNullOrWhiteSpace(copy.SoDangKyCaBiet)?copy.MaVach:copy.SoDangKyCaBiet;
    private void SyncPreviewFromGrid()
    {
        if(grid.CurrentRow?.DataBoundItem is CopyItem selected)
        {
            PreviewCopy=selected;
            PreviewChanged?.Invoke();
        }
    }
    internal void SelectAndPreview(CopyItem? target)
    {
        PreviewCopy=target;
        if(target is not null)
        {
            var idx=copies.IndexOf(target);
            if(idx>=0&&idx<grid.Rows.Count)
            {
                var visibleCell=grid.Rows[idx].Cells.Cast<DataGridViewCell>().FirstOrDefault(c=>c.Visible);
                if(visibleCell is not null)
                {
                    UiGridSelection.MarkExplicit(grid);
                    grid.CurrentCell=visibleCell;
                    grid.Rows[idx].Selected=true;
                }
            }
        }
        PreviewChanged?.Invoke();
    }
}
public static class LabelRenderer
{
    public static bool[] Encode(string code)
    {
        if(string.IsNullOrWhiteSpace(code)||code.Length>40||code.Any(c=>c<' '||c>'~'))throw new InvalidOperationException("Nhãn Code 128 hỗ trợ 1–40 ký tự ASCII in được từ Số ĐKCB; kiểm tra lại thông tin bản sách nếu cần.");
        return new ZXing.OneD.Code128Writer().encode(code);
    }
    public static void Draw(Graphics g,CopyItem copy,RectangleF bounds)
    {
        var code=string.IsNullOrWhiteSpace(copy.SoDangKyCaBiet)?copy.MaVach:copy.SoDangKyCaBiet;
        var bars=Encode(code);using var font=new Font("Segoe UI",9);using var bold=new Font("Segoe UI",10,FontStyle.Bold);var scale=bounds.Width/(bars.Length+20);
        g.FillRectangle(Brushes.White,bounds);g.DrawString("THƯ VIỆN ĐẠI HỌC KIẾN TRÚC ĐÀ NẴNG",font,Brushes.Black,bounds.X,bounds.Y);
        for(int x=0;x<bars.Length;x++)if(bars[x])g.FillRectangle(Brushes.Black,bounds.X+(x+10)*scale,bounds.Y+23,scale,42);
        g.DrawString("Mã ĐKCB: "+code,font,Brushes.Black,bounds.X,bounds.Y+74);
        g.DrawString(copy.KyHieuXepGia??"Chưa có ký hiệu xếp giá",bold,Brushes.Black,new RectangleF(bounds.X,bounds.Y+102,bounds.Width,36));
    }
    public static PrintDocument Document(IReadOnlyList<CopyItem> copies)
    {
        var doc=new PrintDocument{DocumentName="Nhan_DKCB_va_nhan_gay_DAU"};doc.DefaultPageSettings.PaperSize=new PaperSize("A4",827,1169);doc.DefaultPageSettings.Margins=new Margins(40,40,40,40);int index=0;
        doc.BeginPrint+=(_,_)=>index=0;doc.PrintPage+=(_,e)=>
        {
            var area=e.MarginBounds;var width=(area.Width-25)/2f;int rows=Math.Max(1,area.Height/150);
            for(int row=0;row<rows&&index<copies.Count;row++)for(int col=0;col<2&&index<copies.Count;col++)Draw(e.Graphics!,copies[index++],new(area.X+col*(width+25),area.Y+row*150,width,140));e.HasMorePages=index<copies.Count;
        };return doc;
    }
}
