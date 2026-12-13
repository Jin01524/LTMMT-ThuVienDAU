using System.Text;
using System.Text.RegularExpressions;

namespace ThuVienDAU.Catalog;

public sealed record MarcImportData(string Leader, List<MarcLine> Lines, int FieldCount);

public static class MarcFileImporter
{
    private const byte RecordTerminator = 0x1D;
    private const byte FieldTerminator = 0x1E;
    private const byte SubfieldDelimiter = 0x1F;
    private const int MaxFileBytes = 2 * 1024 * 1024;

    public static MarcImportData ParseFile(string path, string? expectedDdc = null)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw new FileNotFoundException("Không tìm thấy tệp MARC21 đã chọn.", path);
        var info = new FileInfo(path);
        if (info.Length == 0)
            throw new InvalidDataException("Tệp MARC21 rỗng.");
        if (info.Length > MaxFileBytes)
            throw new InvalidDataException("Tệp MARC21 vượt quá giới hạn 2 MiB.");

        return ParseBytes(File.ReadAllBytes(path), expectedDdc);
    }

    public static MarcImportData ParseBytes(byte[] rawBytes, string? expectedDdc = null)
    {
        var span = rawBytes.AsSpan();
        if (span.Length >= 3 && span[0] == 0xEF && span[1] == 0xBB && span[2] == 0xBF)
            span = span[3..];
        while (span.Length > 0 && span[0] is (byte)'\r' or (byte)'\n')
            span = span[1..];

        if (span.Length == 0)
            throw new InvalidDataException("Tệp MARC21 không có dữ liệu.");

        // Iso 2709 binary / OPAC export (like opac.nlv.gov.vn) uses 0x1E/0x1F delimiters.
        if (span.IndexOf(FieldTerminator) >= 0)
            return ParseIso2709(span, expectedDdc);

        // Fallback: mnemonic text lines (=LDR, =001, =245 10$a...)
        var text = Encoding.UTF8.GetString(span);
        if (Regex.IsMatch(text, @"^\s*=LDR\b", RegexOptions.Multiline | RegexOptions.IgnoreCase))
            return ParseMnemonicText(text, expectedDdc);

        throw new InvalidDataException("Tệp không đúng định dạng MARC21 (ISO 2709 hoặc văn bản =LDR).");
    }

    private static MarcImportData ParseIso2709(ReadOnlySpan<byte> data, string? expectedDdc)
    {
        var termIndex = data.IndexOf(RecordTerminator);
        var record = termIndex >= 0 ? data[..termIndex] : data;
        while (record.Length > 0 && record[^1] is (byte)'\r' or (byte)'\n')
            record = record[..^1];

        if (record.Length < 25)
            throw new InvalidDataException("Đầu biểu (Leader) của tệp MARC21 không đủ 24 ký tự.");

        var rawLeader = Encoding.ASCII.GetString(record[..24]);
        if (!int.TryParse(rawLeader.AsSpan(12, 5), out var baseAddress) || baseAddress < 25 || baseAddress >= record.Length)
            throw new InvalidDataException("Địa chỉ vùng dữ liệu (Leader[12..17]) trong tệp MARC21 không hợp lệ.");

        var directoryLength = baseAddress - 24 - 1;
        if (directoryLength <= 0 || directoryLength % 12 != 0 || record[baseAddress - 1] != FieldTerminator)
            throw new InvalidDataException("Bảng mục lục trường (Directory) trong tệp MARC21 không hợp lệ.");

        var directory = Encoding.ASCII.GetString(record.Slice(24, directoryLength));
        var dataArea = record[baseAddress..];
        var leader = NormalizeLeader(rawLeader);

        var lines = new List<MarcLine>();
        var group = 0;
        var fieldCount = 0;

        for (var i = 0; i < directory.Length; i += 12)
        {
            var tag = directory.Substring(i, 3);
            if (!Regex.IsMatch(tag, @"\A(00[1-9]|0[1-9][0-9]|[1-9][0-9]{2})\z"))
                throw new InvalidDataException($"Nhãn trường MARC '{tag}' không hợp lệ.");
            if (!int.TryParse(directory.Substring(i + 3, 4), out var fieldLen)
                || !int.TryParse(directory.Substring(i + 7, 5), out var fieldOffset)
                || fieldLen <= 0 || fieldOffset < 0 || fieldOffset + fieldLen > dataArea.Length)
            {
                throw new InvalidDataException($"Vùng dữ liệu của trường {tag} vượt quá kích thước biểu ghi.");
            }

            var fieldBytes = dataArea.Slice(fieldOffset, fieldLen);
            if (fieldBytes.Length > 0 && fieldBytes[^1] == FieldTerminator)
                fieldBytes = fieldBytes[..^1];

            fieldCount++;
            group++;
            if (tag.StartsWith("00", StringComparison.Ordinal))
            {
                var content = SanitizeText(Encoding.UTF8.GetString(fieldBytes));
                if (tag == "008")
                    content = Normalize008(content);
                lines.Add(new MarcLine
                {
                    Nhom = group,
                    NhanTruong = tag,
                    ChiThi1 = " ",
                    ChiThi2 = " ",
                    MaTruongCon = "",
                    NoiDung = content
                });
                continue;
            }

            if (fieldBytes.Length < 2) continue;
            var ind1 = NormalizeIndicator((char)fieldBytes[0], tag, 1);
            var ind2 = NormalizeIndicator((char)fieldBytes[1], tag, 2);
            var subBytes = fieldBytes[2..];

            var subCount = 0;
            var pos = 0;
            while (pos < subBytes.Length)
            {
                if (subBytes[pos] == SubfieldDelimiter)
                {
                    pos++;
                    if (pos >= subBytes.Length) break;
                    var subCode = char.ToLowerInvariant((char)subBytes[pos]);
                    pos++;
                    var nextDelim = subBytes[pos..].IndexOf(SubfieldDelimiter);
                    var valSlice = nextDelim >= 0 ? subBytes.Slice(pos, nextDelim) : subBytes[pos..];
                    pos = nextDelim >= 0 ? pos + nextDelim : subBytes.Length;

                    if (!IsValidSubfieldCode(subCode)) continue;
                    var val = SanitizeText(Encoding.UTF8.GetString(valSlice));
                    lines.Add(new MarcLine
                    {
                        Nhom = group,
                        NhanTruong = tag,
                        ChiThi1 = ind1,
                        ChiThi2 = ind2,
                        MaTruongCon = subCode.ToString(),
                        NoiDung = val
                    });
                    subCount++;
                }
                else
                {
                    var nextDelim = subBytes[pos..].IndexOf(SubfieldDelimiter);
                    pos = nextDelim >= 0 ? pos + nextDelim : subBytes.Length;
                }
            }

            if (subCount == 0)
            {
                var fallbackText = SanitizeText(Encoding.UTF8.GetString(subBytes));
                if (!string.IsNullOrWhiteSpace(fallbackText))
                {
                    lines.Add(new MarcLine
                    {
                        Nhom = group,
                        NhanTruong = tag,
                        ChiThi1 = ind1,
                        ChiThi2 = ind2,
                        MaTruongCon = "a",
                        NoiDung = fallbackText
                    });
                }
                else
                {
                    group--;
                    fieldCount--;
                }
            }
        }

        EnsureDauCompatibility(lines, expectedDdc, ref group, ref fieldCount);
        return new MarcImportData(leader, lines, fieldCount);
    }

    private static MarcImportData ParseMnemonicText(string text, string? expectedDdc)
    {
        var rawLeader = "00000nam a2200000   4500";
        var lines = new List<MarcLine>();
        var group = 0;
        var fieldCount = 0;

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (line.StartsWith("=LDR", StringComparison.OrdinalIgnoreCase))
            {
                var body = line.Length > 6 ? line[6..] : "";
                rawLeader = body.Replace('#', ' ').PadRight(24)[..24];
                continue;
            }
            if (!line.StartsWith('=')) continue;
            if (line.Length < 6) continue;
            var tag = line.Substring(1, 3);
            if (!Regex.IsMatch(tag, @"\A(00[1-9]|0[1-9][0-9]|[1-9][0-9]{2})\z")) continue;

            var payload = line.Length > 6 ? line[6..] : "";
            fieldCount++;
            group++;
            if (tag.StartsWith("00", StringComparison.Ordinal))
            {
                var content = SanitizeText(payload);
                if (tag == "008") content = Normalize008(content.Replace('\\', ' '));
                lines.Add(new MarcLine { Nhom = group, NhanTruong = tag, ChiThi1 = " ", ChiThi2 = " ", MaTruongCon = "", NoiDung = content });
                continue;
            }
            if (payload.Length < 2) { group--; fieldCount--; continue; }
            var ind1 = NormalizeIndicator(payload[0], tag, 1);
            var ind2 = NormalizeIndicator(payload[1], tag, 2);
            var subParts = payload[2..].Split('$', StringSplitOptions.RemoveEmptyEntries);
            var added = 0;
            foreach (var part in subParts)
            {
                var code = char.ToLowerInvariant(part[0]);
                if (!IsValidSubfieldCode(code)) continue;
                lines.Add(new MarcLine { Nhom = group, NhanTruong = tag, ChiThi1 = ind1, ChiThi2 = ind2, MaTruongCon = code.ToString(), NoiDung = SanitizeText(part[1..]) });
                added++;
            }
            if (added == 0) { group--; fieldCount--; }
        }

        if (lines.Count == 0)
            throw new InvalidDataException("Không đọc được trường dữ liệu nào từ tệp MARC21.");

        EnsureDauCompatibility(lines, expectedDdc, ref group, ref fieldCount);
        return new MarcImportData(NormalizeLeader(rawLeader), lines, fieldCount);
    }

    private static void EnsureDauCompatibility(List<MarcLine> lines, string? expectedDdc, ref int group, ref int fieldCount)
    {
        if (!lines.Any(l => l.NhanTruong == "005"))
        {
            group++;
            fieldCount++;
            lines.Insert(0, new MarcLine { Nhom = group, NhanTruong = "005", ChiThi1 = " ", ChiThi2 = " ", MaTruongCon = "", NoiDung = DateTime.UtcNow.ToString("yyyyMMddHHmmss.0") });
        }

        if (!string.IsNullOrWhiteSpace(expectedDdc))
        {
            var normalizedDdc = expectedDdc.Trim().Replace("/", "");
            var hasMatching082 = lines
                .Where(l => l.NhanTruong == "082" && l.ChiThi1 == "1")
                .GroupBy(l => l.Nhom)
                .Any(g => g.Any(x => x.MaTruongCon == "a" && x.NoiDung.Replace("/", "") == normalizedDdc)
                       && g.Any(x => x.MaTruongCon == "2" && (x.NoiDung == "23" || x.NoiDung.StartsWith("23/", StringComparison.Ordinal))));
            if (!hasMatching082)
            {
                group++;
                fieldCount++;
                lines.Add(new MarcLine { Nhom = group, NhanTruong = "082", ChiThi1 = "1", ChiThi2 = "4", MaTruongCon = "a", NoiDung = expectedDdc.Trim() });
                lines.Add(new MarcLine { Nhom = group, NhanTruong = "082", ChiThi1 = "1", ChiThi2 = "4", MaTruongCon = "2", NoiDung = "23" });
            }
        }
    }

    private static string NormalizeLeader(string rawLeader)
    {
        var chars = rawLeader.PadRight(24).ToCharArray()[..24];
        for (var i = 0; i < 24; i++)
        {
            if (chars[i] < 0x20 || chars[i] > 0x7E) chars[i] = ' ';
        }
        if (chars[9] is not (' ' or 'a')) chars[9] = 'a';
        chars[10] = '2'; chars[11] = '2';
        chars[20] = '4'; chars[21] = '5'; chars[22] = '0'; chars[23] = '0';
        for (var i = 0; i < 5; i++)
        {
            if (!char.IsAsciiDigit(chars[i])) chars[i] = '0';
            if (!char.IsAsciiDigit(chars[12 + i])) chars[12 + i] = '0';
        }
        return new string(chars);
    }

    private static string Normalize008(string value)
    {
        var chars = value.PadRight(40)[..40].ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] < 0x20 || chars[i] > 0x7E) chars[i] = ' ';
        }
        return new string(chars);
    }

    private static string NormalizeIndicator(char raw, string tag, int pos)
    {
        var c = raw is '#' or '|' or '_' or '^' ? ' ' : char.ToLowerInvariant(raw);
        if (!(c == ' ' || char.IsAsciiDigit(c) || (c >= 'a' && c <= 'z'))) c = ' ';
        if (tag is "020" or "040" or "250" or "300") return " ";
        if (tag == "082" && pos == 1 && c is not ('0' or '1' or '7')) return "7";
        if (tag == "082" && pos == 2 && c is not (' ' or '0' or '4')) return " ";
        if (tag == "245" && pos == 1 && c is not ('0' or '1')) return "1";
        if (tag == "245" && pos == 2 && !char.IsAsciiDigit(c)) return "0";
        if (tag == "264" && pos == 1 && c is not (' ' or '2' or '3')) return " ";
        if (tag == "264" && pos == 2 && c is not ('0' or '1' or '2' or '3' or '4')) return "1";
        return c.ToString();
    }

    private static bool IsValidSubfieldCode(char c) => char.IsAsciiDigit(c) || (c >= 'a' && c <= 'z');

    private static string SanitizeText(string text)
        => text.Replace("\u001D", "").Replace("\u001E", "").Replace("\u001F", "");
}
