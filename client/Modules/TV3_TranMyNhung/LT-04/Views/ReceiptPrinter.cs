using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using ThuVienDAU.Models;

namespace ThuVienDAU.Circulation;

public static class ReceiptPrinter
{
    public static async Task ShowAsync(IWin32Window owner, SessionInfo session, string kind, int id)
    {
        try
        {
            var receipt = await new CirculationClient(session).Call<ReceiptDocument>("TV3_RECEIPT", new ReceiptQuery(kind, id));
            using var preview = new ReceiptPreviewForm(receipt); preview.ShowDialog(owner);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.Net.Sockets.SocketException or OperationCanceledException or System.Text.Json.JsonException)
        { UiDialog.Show(owner, $"Chưa xem/in được {kind} #{id}. Nếu vừa lưu nghiệp vụ, không lập lại phiếu; vào mục Lịch sử và in phiếu để in lại.\n{ex.Message}", "In phiếu", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}

internal sealed class ReceiptSheetRenderer
{
    private static readonly Color Crimson = ColorTranslator.FromHtml("#b8240b");
    private static readonly Color InkDark = ColorTranslator.FromHtml("#302622");
    private static readonly Color MutedInk = ColorTranslator.FromHtml("#68605c");
    private static readonly Color BorderLine = ColorTranslator.FromHtml("#ded6d0");
    private static readonly Color SoftCard = ColorTranslator.FromHtml("#faf7f5");
    private static readonly Color TableHead = ColorTranslator.FromHtml("#f3ece8");
    private static readonly Color ZebraRow = ColorTranslator.FromHtml("#fcfaf8");
    private static readonly Color PillBg = ColorTranslator.FromHtml("#fff0eb");
    private static readonly Color WarnBg = ColorTranslator.FromHtml("#fff8eb");
    private static readonly Color WarnBorder = ColorTranslator.FromHtml("#e2c48c");

    private readonly ReceiptDocument receipt;
    private readonly ReceiptSlipData slip;

    public ReceiptSheetRenderer(ReceiptDocument receipt)
    {
        this.receipt = receipt;
        slip = receipt.Slip ?? BuildFallbackSlip(receipt);
    }

    private static ReceiptSlipData BuildFallbackSlip(ReceiptDocument doc)
    {
        var rawLines = doc.Lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();
        var meta = new List<ReceiptMetaItem>();
        var body = new List<string[]>();
        foreach (var line in rawLines.SkipWhile(l => l.StartsWith("THƯ VIỆN", StringComparison.OrdinalIgnoreCase)))
        {
            var idx = line.IndexOf(':');
            if (idx > 0 && idx < 28 && !line.StartsWith("TỔNG", StringComparison.OrdinalIgnoreCase))
                meta.Add(new(line[..(idx + 1)].Trim(), line[(idx + 1)..].Trim()));
            else
                body.Add([line]);
        }
        return new ReceiptSlipData(
            doc.Title.ToUpperInvariant(),
            "",
            meta.ToArray(),
            [new("Chi tiết chứng từ", 1.0f)],
            body.Count > 0 ? body.ToArray() : [["(Không có chi tiết)"]],
            Array.Empty<string>(),
            "NGƯỜI LIÊN QUAN",
            "CÁN BỘ THƯ VIỆN");
    }

    private static Font CreateFont(float points, FontStyle style = FontStyle.Regular)
    {
        try { return new Font("Roboto", points, style, GraphicsUnit.Point); }
        catch { return new Font("Segoe UI", points, style, GraphicsUnit.Point); }
    }

    public int MeasureScreenHeight(Graphics g, int sheetWidth, int padding)
    {
        int rowIndex = 0;
        var rect = new RectangleF(padding, padding, sheetWidth - padding * 2, 10000);
        return (int)Math.Ceiling(DrawInternal(g, rect, ref rowIndex, measureOnly: true, pageNumber: 1) + padding);
    }

    public bool DrawPrintPage(Graphics g, Rectangle bounds, ref int nextRowIndex, int pageNumber)
    {
        var rect = new RectangleF(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
        DrawInternal(g, rect, ref nextRowIndex, measureOnly: false, pageNumber);
        return nextRowIndex < slip.Rows.Length;
    }

    public void DrawScreenSheet(Graphics g, int width, int padding)
    {
        int rowIndex = 0;
        var rect = new RectangleF(padding, padding, width - padding * 2, 10000);
        DrawInternal(g, rect, ref rowIndex, measureOnly: false, pageNumber: 1);
    }

    private float DrawInternal(Graphics g, RectangleF bounds, ref int nextRowIndex, bool measureOnly, int pageNumber)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        using var fOrgSmall = CreateFont(8.5f, FontStyle.Bold);
        using var fOrgMain = CreateFont(10.5f, FontStyle.Bold);
        using var fBadge = CreateFont(9.5f, FontStyle.Bold);
        using var fTitle = CreateFont(15f, FontStyle.Bold);
        using var fMetaLbl = CreateFont(9f, FontStyle.Bold);
        using var fMetaVal = CreateFont(9.5f, FontStyle.Regular);
        using var fTblHead = CreateFont(9f, FontStyle.Bold);
        using var fCell = CreateFont(9.25f, FontStyle.Regular);
        using var fNote = CreateFont(9f, FontStyle.Regular);
        using var fSignTitle = CreateFont(9.5f, FontStyle.Bold);
        using var fSignSub = CreateFont(8.5f, FontStyle.Italic);
        using var fFoot = CreateFont(8f, FontStyle.Regular);

        using var bCrimson = new SolidBrush(Crimson);
        using var bInk = new SolidBrush(InkDark);
        using var bMuted = new SolidBrush(MutedInk);
        using var bCard = new SolidBrush(SoftCard);
        using var bHead = new SolidBrush(TableHead);
        using var bZebra = new SolidBrush(ZebraRow);
        using var bPill = new SolidBrush(PillBg);
        using var bWarn = new SolidBrush(WarnBg);
        using var pBorder = new Pen(BorderLine, 1f);
        using var pCrimson = new Pen(Crimson, 2f);
        using var pWarn = new Pen(WarnBorder, 1f);

        float y = bounds.Top;
        float w = bounds.Width;

        // 1. Header with logo and institutional title
        float logoSize = 44f;
        if (!measureOnly)
        {
            g.DrawImage(UiTheme.Logo, new RectangleF(bounds.Left, y, logoSize, logoSize));
            g.DrawString("TRƯỜNG ĐẠI HỌC KIẾN TRÚC ĐÀ NẴNG", fOrgSmall, bMuted, bounds.Left + logoSize + 12f, y + 3f);
            g.DrawString("THƯ VIỆN TRƯỜNG ĐẠI HỌC KIẾN TRÚC ĐÀ NẴNG", fOrgMain, bInk, bounds.Left + logoSize + 12f, y + 20f);

            if (!string.IsNullOrWhiteSpace(slip.DocumentNumber))
            {
                var badgeText = slip.DocumentNumber;
                var badgeSize = g.MeasureString(badgeText, fBadge);
                var badgeRect = new RectangleF(bounds.Right - badgeSize.Width - 20f, y + 6f, badgeSize.Width + 20f, 26f);
                g.FillRectangle(bPill, badgeRect);
                using var pPill = new Pen(Crimson, 1f);
                g.DrawRectangle(pPill, badgeRect.X, badgeRect.Y, badgeRect.Width, badgeRect.Height);
                using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(badgeText, fBadge, bCrimson, badgeRect, sfCenter);
            }
        }
        y += logoSize + 10f;
        if (!measureOnly) g.DrawLine(pCrimson, bounds.Left, y, bounds.Right, y);
        y += 12f;

        // 2. Document Title
        using var sfTitle = new StringFormat { Alignment = StringAlignment.Center };
        var titleHeight = g.MeasureString(slip.DocumentTypeLabel, fTitle, (int)w).Height;
        if (!measureOnly)
            g.DrawString(slip.DocumentTypeLabel, fTitle, bCrimson, new RectangleF(bounds.Left, y, w, titleHeight + 4f), sfTitle);
        y += titleHeight + 12f;

        // 3. Metadata Card (on first page only)
        if (pageNumber == 1 && slip.Metadata.Length > 0)
        {
            float colW = (w - 28f) / 2f;
            float lblW = 116f;
            var metaRows = (int)Math.Ceiling(slip.Metadata.Length / 2.0);
            var rowHeights = new float[metaRows];
            for (int r = 0; r < metaRows; r++)
            {
                float maxH = 0f;
                for (int c = 0; c < 2; c++)
                {
                    int idx = r * 2 + c;
                    if (idx >= slip.Metadata.Length) continue;
                    var item = slip.Metadata[idx];
                    var lblH = g.MeasureString(item.Label, fMetaLbl, (int)lblW).Height;
                    var valH = g.MeasureString(item.Value, fMetaVal, (int)(colW - lblW - 8f)).Height;
                    maxH = Math.Max(maxH, Math.Max(18f, Math.Max(lblH, valH) + 4f));
                }
                rowHeights[r] = maxH;
            }
            float cardH = 18f + rowHeights.Sum() + Math.Max(0, metaRows - 1) * 4f;
            if (!measureOnly)
            {
                var cardRect = new RectangleF(bounds.Left, y, w, cardH);
                g.FillRectangle(bCard, cardRect);
                g.DrawRectangle(pBorder, cardRect.X, cardRect.Y, cardRect.Width, cardRect.Height);

                float cy = y + 9f;
                for (int r = 0; r < metaRows; r++)
                {
                    for (int c = 0; c < 2; c++)
                    {
                        int idx = r * 2 + c;
                        if (idx >= slip.Metadata.Length) continue;
                        var item = slip.Metadata[idx];
                        float cx = bounds.Left + 12f + c * (colW + 8f);
                        g.DrawString(item.Label, fMetaLbl, bMuted, new RectangleF(cx, cy, lblW, rowHeights[r]));
                        g.DrawString(item.Value, fMetaVal, bInk, new RectangleF(cx + lblW, cy, colW - lblW - 4f, rowHeights[r]));
                    }
                    cy += rowHeights[r] + 4f;
                }
            }
            y += cardH + 14f;
        }

        // 4. Structured Table
        if (slip.Columns.Length > 0)
        {
            float totalWeight = Math.Max(0.01f, slip.Columns.Sum(c => c.Weight));
            float[] colWidths = slip.Columns.Select(c => w * (c.Weight / totalWeight)).ToArray();

            float headerH = 28f;
            if (!measureOnly)
            {
                g.FillRectangle(bHead, bounds.Left, y, w, headerH);
                g.DrawRectangle(pBorder, bounds.Left, y, w, headerH);
                float hx = bounds.Left;
                for (int c = 0; c < slip.Columns.Length; c++)
                {
                    var sfH = new StringFormat
                    {
                        Alignment = slip.Columns[c].AlignRight ? StringAlignment.Far : StringAlignment.Near,
                        LineAlignment = StringAlignment.Center,
                        Trimming = StringTrimming.EllipsisCharacter
                    };
                    g.DrawString(slip.Columns[c].Header, fTblHead, bInk, new RectangleF(hx + 6f, y, colWidths[c] - 12f, headerH), sfH);
                    if (c > 0) g.DrawLine(pBorder, hx, y, hx, y + headerH);
                    hx += colWidths[c];
                }
            }
            y += headerH;

            float reserveBottom = 140f;
            while (nextRowIndex < slip.Rows.Length)
            {
                var row = slip.Rows[nextRowIndex];
                float rowH = 24f;
                for (int c = 0; c < Math.Min(row.Length, slip.Columns.Length); c++)
                {
                    var textH = g.MeasureString(row[c] ?? "", fCell, (int)Math.Max(20f, colWidths[c] - 12f)).Height;
                    rowH = Math.Max(rowH, textH + 12f);
                }
                if (!measureOnly && bounds.Height < 5000f && y + rowH > bounds.Bottom - reserveBottom && nextRowIndex > 0)
                {
                    break; // Paginate cleanly before next row
                }

                if (!measureOnly)
                {
                    if (nextRowIndex % 2 == 1) g.FillRectangle(bZebra, bounds.Left, y, w, rowH);
                    g.DrawRectangle(pBorder, bounds.Left, y, w, rowH);
                    float cx = bounds.Left;
                    for (int c = 0; c < slip.Columns.Length; c++)
                    {
                        var val = c < row.Length ? (row[c] ?? "") : "";
                        var sfC = new StringFormat
                        {
                            Alignment = slip.Columns[c].AlignRight ? StringAlignment.Far : StringAlignment.Near,
                            LineAlignment = StringAlignment.Center
                        };
                        g.DrawString(val, fCell, bInk, new RectangleF(cx + 6f, y + 3f, colWidths[c] - 12f, rowH - 6f), sfC);
                        if (c > 0) g.DrawLine(pBorder, cx, y, cx, y + rowH);
                        cx += colWidths[c];
                    }
                }
                y += rowH;
                nextRowIndex++;
            }
            y += 14f;
        }

        // 5. Footnotes + Signatures (drawn on final page)
        if (nextRowIndex >= slip.Rows.Length)
        {
            if (slip.Footnotes.Length > 0)
            {
                float noteTextH = 0f;
                foreach (var note in slip.Footnotes)
                    noteTextH += g.MeasureString(note, fNote, (int)(w - 20f)).Height + 3f;
                float noteBoxH = noteTextH + 12f;
                if (!measureOnly)
                {
                    g.FillRectangle(bWarn, bounds.Left, y, w, noteBoxH);
                    g.DrawRectangle(pWarn, bounds.Left, y, w, noteBoxH);
                    float ny = y + 7f;
                    foreach (var note in slip.Footnotes)
                    {
                        var nh = g.MeasureString(note, fNote, (int)(w - 20f)).Height;
                        g.DrawString(note, fNote, bInk, new RectangleF(bounds.Left + 10f, ny, w - 20f, nh + 2f));
                        ny += nh + 3f;
                    }
                }
                y += noteBoxH + 18f;
            }

            // Signatures
            float signH = 74f;
            if (!measureOnly)
            {
                float halfW = w / 2f;
                using var sfSig = new StringFormat { Alignment = StringAlignment.Center };
                g.DrawString(slip.LeftSignerTitle, fSignTitle, bInk, new RectangleF(bounds.Left, y, halfW, 18f), sfSig);
                g.DrawString("(Ký và ghi rõ họ tên)", fSignSub, bMuted, new RectangleF(bounds.Left, y + 18f, halfW, 16f), sfSig);

                g.DrawString(slip.RightSignerTitle, fSignTitle, bInk, new RectangleF(bounds.Left + halfW, y, halfW, 18f), sfSig);
                g.DrawString("(Ký và ghi rõ họ tên)", fSignSub, bMuted, new RectangleF(bounds.Left + halfW, y + 18f, halfW, 16f), sfSig);
            }
            y += signH + 10f;
        }

        if (!measureOnly)
        {
            using var sfFoot = new StringFormat { Alignment = StringAlignment.Center };
            float footY = bounds.Height < 5000f ? bounds.Bottom - 16f : y;
            g.DrawString($"Hệ thống Thư viện Đại học Kiến trúc Đà Nẵng · Trang {pageNumber}", fFoot, bMuted, new RectangleF(bounds.Left, footY, w, 16f), sfFoot);
        }
        if (bounds.Height >= 5000f) y += 22f;

        return y;
    }
}

public sealed partial class ReceiptPreviewForm : StyledForm
{
    private sealed class ReceiptSheetCanvas : Panel
    {
        private readonly ReceiptSheetRenderer renderer;
        private readonly int paddingPx = 32;

        public ReceiptSheetCanvas(ReceiptSheetRenderer renderer)
        {
            this.renderer = renderer;
            DoubleBuffered = true;
            BackColor = Color.White;
            Width = UiTheme.Px(780);
            UpdateMeasuredHeight();
        }

        public void UpdateMeasuredHeight()
        {
            using var g = CreateGraphics();
            Height = Math.Max(UiTheme.Px(540), renderer.MeasureScreenHeight(g, Width, paddingPx));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using var pen = new Pen(ColorTranslator.FromHtml("#d7cec8"), 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            renderer.DrawScreenSheet(e.Graphics, Width, paddingPx);
        }
    }

    public string ReceiptText { get; }

    public ReceiptPreviewForm(ReceiptDocument receipt)
    {
        Text = receipt.Title;
        Size = UiTheme.Size(960, 760);
        StartPosition = FormStartPosition.CenterParent;
        ReceiptText = string.Join(Environment.NewLine, receipt.Lines);

        var renderer = new ReceiptSheetRenderer(receipt);
        var canvasHost = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = UiTheme.Canvas,
            Padding = new Padding(UiTheme.Px(24))
        };
        var sheet = new ReceiptSheetCanvas(renderer);
        void CenterSheet()
        {
            var left = Math.Max(UiTheme.Px(20), (canvasHost.ClientSize.Width - sheet.Width) / 2);
            sheet.Location = new Point(left, UiTheme.Px(20));
        }
        canvasHost.Controls.Add(sheet);
        canvasHost.Resize += (_, _) => CenterSheet();
        CenterSheet();

        var copyBtn = Ui.Button("Sao chép nội dung", () =>
        {
            try
            {
                Clipboard.SetText(ReceiptText);
                UiDialog.Show(this, "Đã sao chép nội dung chứng từ vào clipboard.", "Sao chép", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException or InvalidOperationException)
            {
                UiDialog.Show(this, "Không sao chép được lúc này: " + ex.Message, "Sao chép", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        });
        var back = Ui.Button("Quay lại", () => { DialogResult = DialogResult.Cancel; Close(); });
        back.DialogResult = DialogResult.Cancel;
        var print = Ui.Button("Xem trước / In", () =>
        {
            try
            {
                using var document = new PrintDocument { DocumentName = receipt.Title };
                document.DefaultPageSettings.Margins = new Margins(55, 55, 55, 55);
                int nextRow = 0;
                int pageNumber = 0;
                document.BeginPrint += (_, _) => { nextRow = 0; pageNumber = 0; };
                document.PrintPage += (_, e) =>
                {
                    pageNumber++;
                    var graphics = e.Graphics ?? throw new InvalidOperationException("Không có vùng vẽ máy in.");
                    e.HasMorePages = renderer.DrawPrintPage(graphics, e.MarginBounds, ref nextRow, pageNumber);
                };
                using var dialog = new PrintPreviewDialog { Document = document, Width = 1050, Height = 760 };
                dialog.ShowDialog(this);
            }
            catch (Exception ex) when (ex is InvalidPrinterException or System.ComponentModel.Win32Exception or InvalidOperationException)
            { UiDialog.Show(this, "Không mở được máy in. Nội dung phiếu vẫn được giữ để xem/in lại.\n" + ex.Message); }
        }, true);

        var footer = Ui.Footer("Kiểm tra thông tin chứng từ trước khi in.", copyBtn, back, print);
        Controls.Add(canvasHost);
        if (footer is not null) { footer.Dock = DockStyle.Bottom; Controls.Add(footer); }
        AcceptButton = print;
        CancelButton = back;
    }
}
