namespace ThuVienDAU.Configuration;

internal static class BusinessConfigurationFile
{
    internal static string Path => System.IO.Path.Combine(AppContext.BaseDirectory, "Cau_hinh_du_an.json");

    // Allow replacement while a request reads its complete old-file snapshot on Windows.
    private static StreamReader OpenReader() => new(new FileStream(Path, FileMode.Open,
        FileAccess.Read, FileShare.Read | FileShare.Delete));

    internal static string Read()
    {
        using var reader = OpenReader();
        return reader.ReadToEnd();
    }

    internal static async Task<string> ReadAsync(CancellationToken ct)
    {
        using var reader = OpenReader();
        return await reader.ReadToEndAsync(ct);
    }
}
