# Synthetic photo and migration-script checks; never connects to SQL Server.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = [System.Security.SecurityElement]::Escape((Join-Path $root 'Garage_spare_parts.csproj'))
$source = [System.Security.SecurityElement]::Escape((Join-Path $root 'Data/ProductImages.cs'))
$temp = Join-Path ([IO.Path]::GetTempPath()) ('GarageProductImages_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$project" /><Compile Include="$source" Link="ProductImages.cs" /></ItemGroup>
</Project>
"@ | Set-Content (Join-Path $temp 'PhotoTest.csproj') -Encoding UTF8
@'
using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SkiaSharp;

var checks=0;
void Check(bool ok,string label)
{
    if(!ok) throw new Exception(label);
    checks++;
}
using var bitmap=new SKBitmap(1600,900);
bitmap.Erase(SKColors.CornflowerBlue);
using var synthetic=SKImage.FromBitmap(bitmap);
foreach(var fmt in new[]{SKEncodedImageFormat.Jpeg,SKEncodedImageFormat.Png,SKEncodedImageFormat.Webp})
{
    using var source=synthetic.Encode(fmt,90);
    var output=ProductImages.EncodeWebP(source.ToArray());
    Check(output!=null && output.AsSpan(8,4).SequenceEqual("WEBP"u8),$"{fmt} to WebP");
    using var resized=SKBitmap.Decode(output);
    Check(resized.Width==1200 && resized.Height==675,$"{fmt} resized proportionally");
}
var gif=Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");
Check(ProductImages.EncodeWebP(gif)!=null,"GIF to still WebP");
byte[] bmp=[0x42,0x4d,58,0,0,0,0,0,0,0,54,0,0,0,40,0,0,0,1,0,0,0,1,0,0,0,1,0,24,0,0,0,0,0,4,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,255,0];
Check(ProductImages.EncodeWebP(bmp)!=null,"BMP to WebP");
Check(ProductImages.EncodeWebP("<svg/>"u8.ToArray())==null,"Reject non-photo");
Check(ProductImages.EncodeWebP(new byte[ProductImages.MaxUploadBytes+1])==null,"Reject oversize");
var webRoot=args[0];
var webp=ProductImages.EncodeWebP(gif)!;
var url=await ProductImages.SaveAsync(webRoot,webp,default);
Check(url.StartsWith("/images/products/") && url.EndsWith(".webp"),"Relative public URL");
Check(ProductImages.Resolve(webRoot,1,url)=="~"+url,"Read same uploaded photo");
File.WriteAllBytes(Path.Combine(webRoot,"images","products","1.webp"),webp);
Check(ProductImages.Resolve(webRoot,1,"https://external.invalid/photo.webp")=="~/images/products/1.webp","Never serve an arbitrary URL; use legacy file");
ProductImages.DiscardUncommitted(webRoot,url);
Check(ProductImages.Resolve(webRoot,1,url)=="~/images/products/1.webp","Remove uncommitted file without touching legacy");
using var db=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
    .UseSqlServer("Server=not-connected.invalid;Database=Garage_spare_parts;Integrated Security=true;").Options);
var sql=db.GetService<IMigrator>().GenerateScript("20261218090000_UserCivilId","20261219130000_ProductImageUrl");
Check(sql.Contains("ADD [ImageUrl] nvarchar(120) NULL")&&!sql.Contains("DROP TABLE"),"Add one nullable URL column only");
Console.WriteLine($"PASS {checks} product photo and migration script checks; no database connection.");
'@ | Set-Content (Join-Path $temp 'Program.cs') -Encoding UTF8
try {
    dotnet run --project (Join-Path $temp 'PhotoTest.csproj') -c Release -- $temp
    if ($LASTEXITCODE -ne 0) { throw "Product photo checks failed." }
} finally {
    Remove-Item -LiteralPath $temp -Recurse -Force
}
