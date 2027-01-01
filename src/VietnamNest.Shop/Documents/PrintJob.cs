using OpenNest.Reporting;
using PdfSharp.Pdf;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Documents;

/// <summary>One PDF file from its first page to the finished file on disk.</summary>
internal sealed class PrintJob
{
    private readonly PdfDocument pdf;
    private readonly List<PrintPage> pages = [];

    private PrintJob(PdfDocument pdf) => this.pdf = pdf;

    public IReadOnlyList<PrintPage> Pages => pages;

    public PrintPage AddPage(double widthMm, double heightMm)
    {
        var page = new PrintPage(pdf.AddPage(), widthMm, heightMm);
        pages.Add(page);
        return page;
    }

    /// <summary>Draws every page, then replaces the file whole. Documents are drawn one at a time.</summary>
    public static void Write(string path, string title, Action<PrintJob> draw)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        lock (NestPdfWriter.RenderLock)
        {
            ReportFonts.Initialize();
            using var pdf = new PdfDocument();
            pdf.Info.Title = PrintText.Clean(title);
            pdf.Info.Creator = "VietnamNest";
            pdf.Options.CompressContentStreams = true;
            // Opens the print dialog at actual size: a template fitted to the paper is useless.
            pdf.ViewerPreferences.Elements.SetName(PartLabelWriter.PrintScalingKey, "/None");
            var job = new PrintJob(pdf);
            try
            {
                draw(job);
            }
            finally
            {
                job.pages.ForEach(page => page.Dispose());
            }
            Save(pdf, path);
        }
    }

    private static void Save(PdfDocument pdf, string path)
    {
        try
        {
            AtomicFile.Write(path, stream => pdf.Save(stream, false), keepBackup: false);
        }
        catch (ShopDataException error) when (error.Fault == DataFault.Blocked && File.Exists(path))
        {
            throw new ShopDataException(DataFault.Blocked,
                $"Không ghi đè được file {Path.GetFileName(path)}. File đang mở thì đóng lại, rồi in lần nữa.",
                path, error);
        }
    }
}
