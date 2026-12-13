namespace ThuVienDAU.ServerLauncher;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.SetDefaultFont(LauncherTheme.Font());
        Application.Run(new ServerLauncherForm());
    }
}
