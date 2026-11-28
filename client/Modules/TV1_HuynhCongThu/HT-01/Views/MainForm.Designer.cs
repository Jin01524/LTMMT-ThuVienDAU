#nullable enable
namespace ThuVienDAU.Forms;
partial class MainForm
{
    private System.ComponentModel.IContainer? components;
    private UiShell shell=null!;
    protected override void Dispose(bool disposing){if(disposing)components?.Dispose();base.Dispose(disposing);}
    private void InitializeComponent()
    {
        components=new System.ComponentModel.Container();SuspendLayout();
        shell=new UiShell{Dock=DockStyle.Fill,Name="LibraryShell"};Controls.Add(shell);
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.None;
        ClientSize=UiTheme.Size(1366,768);MinimumSize=UiTheme.Size(1000,650);
        StartPosition=FormStartPosition.CenterScreen;Name="MainForm";Text="Thư viện DAU · Đại học Kiến trúc Đà Nẵng";
        ResumeLayout(true);
    }
}
