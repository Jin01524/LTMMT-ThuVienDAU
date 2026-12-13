using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace ThuVienDAU.ServerLauncher;

internal static class LauncherTheme
{
    internal static readonly Color Primary = ColorTranslator.FromHtml("#b8240b");
    internal static readonly Color Ink = ColorTranslator.FromHtml("#302622");
    internal static readonly Color Muted = ColorTranslator.FromHtml("#68605c");
    internal static readonly Color Line = ColorTranslator.FromHtml("#e5dfdb");
    internal static readonly Color Success = ColorTranslator.FromHtml("#21603f");
    private static readonly PrivateFontCollection Fonts = new();
    private static readonly List<IntPtr> FontMemory = [];
    private static readonly Dictionary<(float, FontStyle), Font> FontCache = [];

    [DllImport("gdi32.dll")]
    private static extern IntPtr AddFontMemResourceEx(IntPtr memory, uint length, IntPtr reserved, ref uint count);

    static LauncherTheme()
    {
        foreach (var name in new[] { "Roboto-Regular.ttf", "Roboto-Bold.ttf" })
        {
            using var stream = typeof(LauncherTheme).Assembly.GetManifestResourceStream("ServerLauncher." + name)
                ?? throw new InvalidOperationException("Thiếu font Roboto được đóng gói trong chương trình.");
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            var bytes = buffer.ToArray();
            var memory = Marshal.AllocCoTaskMem(bytes.Length);
            Marshal.Copy(bytes, 0, memory, bytes.Length);
            Fonts.AddMemoryFont(memory, bytes.Length);
            uint count = 0;
            AddFontMemResourceEx(memory, (uint)bytes.Length, IntPtr.Zero, ref count);
            FontMemory.Add(memory); // Private GDI font data must live as long as the native controls.
        }
    }

    internal static Font Font(float points = 10, FontStyle style = FontStyle.Regular)
    {
        if (!FontCache.TryGetValue((points, style), out var font))
            FontCache[(points, style)] = font = new Font(Fonts.Families.First(f => f.Name == "Roboto"), points, style);
        return font;
    }

    internal static Image LoadLogo()
    {
        using var stream = typeof(LauncherTheme).Assembly.GetManifestResourceStream("ServerLauncher.logo-dau.png")
            ?? throw new InvalidOperationException("Thiếu logo trường.");
        using var image = Image.FromStream(stream);
        return new Bitmap(image);
    }
}
