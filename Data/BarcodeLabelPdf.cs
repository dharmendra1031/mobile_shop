using System.Data;
using System.Globalization;
using Garage_spare_parts.Models;
using Microsoft.Reporting.NETCore;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using SkiaSharp;

namespace Garage_spare_parts.Data;

public static class BarcodeLabelPdf
{
    // The existing RDLC is 60 × 40 mm. Its 1 mm built-in margins are replaced by the selected roll margins.
    private const int TemplateWidth=60, TemplateHeight=40, TemplateMargin=1;
    private const int TemplateContentWidth=TemplateWidth-2*TemplateMargin;
    private const int TemplateContentHeight=TemplateHeight-2*TemplateMargin;
    // The RDLC fits a 51 mm × 17 mm (3:1) barcode image into the content.
    public const decimal BarWidthRatio=51m/TemplateContentWidth;
    public const decimal BarHeightRatio=17m/TemplateContentHeight;
    private const int RollMarginMm=1;

    public static BarcodeLabelSize ApplyRollSettings(Product product,BarcodeLabelInput input,GeneralPreferences preferences)
    {
        input.WidthMm=preferences.LabelWidthMm;
        input.HeightMm=preferences.LabelHeightMm;
        input.MarginMm=RollMarginMm;
        var ean=product.BarcodeFormat==BarcodeFormat.Ean13;
        var minimumModule=ean?0.264m:0.25m;
        var minimumBars=ean?18m:12m;
        var modules=BarcodeNumbers.ModuleCount(product.Barcode??"",product.BarcodeFormat);
        var lines=3+(input.ShowCompany?1:0)+(input.ShowArabic&&!string.IsNullOrWhiteSpace(product.ArabicName)?1:0);
        var width=(int)Math.Ceiling(2*RollMarginMm + modules*minimumModule/BarWidthRatio);
        var height=(int)Math.Ceiling(2*RollMarginMm + Math.Max(lines*3+minimumBars,minimumBars/BarHeightRatio));
        return new(input.WidthMm,input.HeightMm,input.MarginMm,width,height);
    }
    private static readonly string[] Code128Widths=
    [
        "212222","222122","222221","121223","121322","131222","122213","122312","132212","221213","221312",
        "231212","112232","122132","122231","113222","123122","123221","223211","221132","221231","213212",
        "223112","312131","311222","321122","321221","312212","322112","322211","212123","212321","232121",
        "111323","131123","131321","112313","132113","132311","211313","231113","231311","112133","112331",
        "132131","113123","113321","133121","313121","211331","231131","213113","213311","213131","311123",
        "311321","331121","312113","312311","332111","314111","221411","431111","111224","111422","121124",
        "121421","141122","141221","112214","112412","122114","122411","142112","142211","241211","221114",
        "413111","241112","134111","111242","121142","121241","114212","124112","124211","411212","421112",
        "421211","212141","214121","412121","111143","111341","131141","114113","114311","411113","411311",
        "113141","114131","311141","411131","211412","211214","211232","2331112",
    ];
    private static readonly string[] EanLeft=["0001101","0011001","0010011","0111101","0100011","0110001","0101111","0111011","0110111","0001011"];
    private static readonly string[] EanParity=["LLLLLL","LLGLGG","LLGGLG","LLGGGL","LGLLGG","LGGLLG","LGGGLL","LGLGLG","LGLGGL","LGGLGL"];

    public static string Modules(string barcode,BarcodeFormat format)
    {
        if(!BarcodeNumbers.Valid(barcode,format))
            throw new ArgumentException("Invalid product barcode.",nameof(barcode));
        static string Invert(string s) => new(s.Select(c=>c=='0'?'1':'0').ToArray());
        if(format==BarcodeFormat.Ean13)
        {
            var parity=EanParity[barcode[0]-'0'];
            var left=string.Concat(barcode.Skip(1).Take(6).Select((c,i)=>
                parity[i]=='L'?EanLeft[c-'0']:new string(Invert(EanLeft[c-'0']).Reverse().ToArray())));
            return new string('0',11)+"101"+left+"01010"+string.Concat(barcode.Skip(7).Select(c=>Invert(EanLeft[c-'0'])))+"101"+new string('0',11);
        }
        var numeric=barcode.Length%2==0 && barcode.All(char.IsAsciiDigit);
        var values=numeric?Enumerable.Range(0,barcode.Length/2).Select(i=>int.Parse(barcode.AsSpan(i*2,2),CultureInfo.InvariantCulture)).ToArray()
            :barcode.Select(c=>c-32).ToArray();
        var start=numeric?105:104;
        var checksum=(start+values.Select((value,i)=>value*(i+1)).Sum())%103;
        return new string('0',10)+string.Concat(new[]{start}.Concat(values).Concat(new[]{checksum,106})
            .Select(value=>string.Concat(Code128Widths[value].Select((w,i)=>new string(i%2==0?'1':'0',w-'0')))))+new string('0',10);
    }

    private static byte[] RenderBars(string modules)
    {
        const int pixelsPerModule=6;
        var width=modules.Length*pixelsPerModule;
        var height=width/3;
        using var bitmap=new SKBitmap(width,height);
        using var canvas=new SKCanvas(bitmap);
        using var black=new SKPaint { Color=SKColors.Black, IsAntialias=false };
        canvas.Clear(SKColors.White);
        for(var i=0;i<modules.Length;i++)
            if(modules[i]=='1') canvas.DrawRect(i*pixelsPerModule,0,pixelsPerModule,height,black);
        using var image=SKImage.FromBitmap(bitmap);
        using var png=image.Encode(SKEncodedImageFormat.Png,100);
        return png.ToArray();
    }

    public static byte[] Render(Product product,BarcodeLabelInput input,string company,string currency)
    {
        var barcode=product.Barcode??"";
        var contentWidth=input.WidthMm-2*input.MarginMm;
        var contentHeight=input.HeightMm-2*input.MarginMm;
        if(contentWidth<=0 || contentHeight<=0 || input.Quantity is <1 or >100)
            throw new ArgumentOutOfRangeException(nameof(input));

        const string prefix="Garage_spare_parts.Reports.";
        var assembly=typeof(BarcodeLabelPdf).Assembly;
        using var schema=assembly.GetManifestResourceStream(prefix+"BarcodeLabelDataSet.xsd")
            ??throw new InvalidOperationException("Barcode label dataset schema is missing.");
        using var template=assembly.GetManifestResourceStream(prefix+"BarcodeLabel.rdlc")
            ??throw new InvalidOperationException("Barcode label RDLC is missing.");
        using var data=new DataSet();
        data.ReadXmlSchema(schema);
        var table=data.Tables["BarcodeDataSet"]!;
        var itemName=input.ShowArabic && !string.IsNullOrWhiteSpace(product.ArabicName) && product.ArabicName!=product.Name
            ? product.Name+" / "+product.ArabicName : product.Name;
        var priceText=string.Join(" · ",new[]{product.Code,
            input.ShowPrice?currency+" "+product.SellingPrice.ToString("N3",CultureInfo.InvariantCulture):"",
            input.ShowCompany?company:""}.Where(x=>!string.IsNullOrWhiteSpace(x)));
        table.Rows.Add(itemName,barcode,RenderBars(Modules(barcode,product.BarcodeFormat)),priceText);
        using var report=new LocalReport();
        report.LoadReportDefinition(template);
        report.DataSources.Add(new ReportDataSource(table.TableName,table));
        using var rendered=new MemoryStream(report.Render("PDF"),false);

        // Media dimensions, margins and copies belong to the selected label roll.
        // Crop only the native 1 mm outside the original layout and map the PDF onto the selected media.
        using var source=XPdfForm.FromStream(rendered);
        if(source.PageCount!=1)throw new InvalidOperationException("The barcode RDLC must render exactly one label page.");
        using var labels=new PdfDocument();
        for(var i=0;i<input.Quantity;i++)
        {
            var page=labels.AddPage();
            page.Width=XUnit.FromMillimeter(input.WidthMm);
            page.Height=XUnit.FromMillimeter(input.HeightMm);
            using var graphics=XGraphics.FromPdfPage(page);
            var margin=XUnit.FromMillimeter(input.MarginMm).Point;
            var width=XUnit.FromMillimeter(contentWidth).Point;
            var height=XUnit.FromMillimeter(contentHeight).Point;
            var xScale=width/TemplateContentWidth;
            var yScale=height/TemplateContentHeight;
            graphics.IntersectClip(new XRect(margin,margin,width,height));
            graphics.DrawImage(source,margin-TemplateMargin*xScale,margin-TemplateMargin*yScale,
                TemplateWidth*xScale,TemplateHeight*yScale);
        }
        using var output=new MemoryStream();
        labels.Save(output,false);
        return output.ToArray();
    }
}
