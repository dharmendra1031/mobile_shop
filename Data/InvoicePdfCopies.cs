using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
namespace Garage_spare_parts.Data;

// Repeat rendered pages in collated order without any business posting.
public static class InvoicePdfCopies
{
 public static byte[] Repeat(byte[] single,int copies)
 {
  if(copies is <1 or >10)throw new ArgumentOutOfRangeException(nameof(copies));
  if(copies==1)return single;
  using var input=new MemoryStream(single,false);
  using var source=PdfReader.Open(input,PdfDocumentOpenMode.Import);
  using var output=new PdfDocument();
  for(int copy=0;copy<copies;copy++)
   foreach(PdfPage page in source.Pages)output.AddPage(page);
  using var bytes=new MemoryStream();
  output.Save(bytes,false);
  return bytes.ToArray();
 }
}
