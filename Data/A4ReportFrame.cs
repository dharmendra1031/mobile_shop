using PdfSharp.Drawing;
using PdfSharp.Pdf.IO;

namespace Garage_spare_parts.Data;

// Draw the page frame after pagination so it repeats on every A4 report page.
// Existing PDFsharp dependency; no changes to report values or printer settings.
internal static class A4ReportFrame
{
    public static byte[] Add(byte[] rendered)
    {
        using var input=new MemoryStream(rendered,false);
        using var document=PdfReader.Open(input,PdfDocumentOpenMode.Modify);
        foreach(var page in document.Pages)
        {
            using var graphics=XGraphics.FromPdfPage(page,XGraphicsPdfPageOptions.Append);
            const double inset=30;
            var pen=new XPen(XColor.FromArgb(71,85,105),0.75);
            graphics.DrawRectangle(pen,inset,inset,page.Width.Point-2*inset,page.Height.Point-2*inset);
        }
        using var output=new MemoryStream();
        document.Save(output,false);
        return output.ToArray();
    }
}
