using System.Globalization;
using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Data;
public static class MasterCodes
{
    public static bool Automatic(LookupKind kind) => kind is not (LookupKind.PaymentType or LookupKind.Unit);
    public static string Arabic(string name,string? arabic) => string.IsNullOrWhiteSpace(arabic) ? name.Trim() : arabic.Trim();
    public static async Task<string> NextCustomerAsync(AppDbContext db, CancellationToken ct)
    {
        var next = await db.Database.SqlQueryRaw<long>(
            "SELECT COALESCE(MAX(TRY_CONVERT(bigint, Code)), 0) + 1 AS [Value] FROM dbo.Customers")
            .SingleAsync(ct);
        return (next + 1).ToString(CultureInfo.InvariantCulture);
    }
    public static async Task<string> NextAsync(AppDbContext db,string scope,CancellationToken ct,LookupKind? kind=null)
    {
        // Identifiers are limited to the following fixed names and enum values.
        var table=scope switch
        {
            "Branches" or "Customers" or "Suppliers" or "Products" or "Technicians" or "GarageServices" or "ServicePackages" => scope,
            "Lookups" when kind.HasValue && Enum.IsDefined(kind.Value) && Automatic(kind.Value) => scope,
            _ => throw new ArgumentOutOfRangeException(nameof(scope))
        };
        var suffix=table=="Lookups" ? "Lookup"+((int)kind!.Value).ToString(CultureInfo.InvariantCulture) : table;
        var where=table=="Lookups" ? " AND Kind="+((int)kind!.Value).ToString(CultureInfo.InvariantCulture) : "";
        while(true)
        {
            var value=(await db.Database.SqlQueryRaw<long>("SELECT NEXT VALUE FOR dbo.SeqCode_"+suffix+" AS [Value]").ToListAsync(ct)).Single();
            var code=value.ToString(CultureInfo.InvariantCulture);
            // Explicit Excel codes can exist; never issue an already occupied value.
            var exists=await db.Database.SqlQueryRaw<int>("SELECT 1 AS [Value] FROM dbo."+table+" WHERE Code={0}"+where,code).AnyAsync(ct);
            if(!exists)return code;
        }
    }
    // Read-only preview for the same fixed scopes used by NextAsync.
    // Opening/reloading a form does not consume a sequence value.
    public static Task<string> PreviewBranchAsync(AppDbContext db,CancellationToken ct)
        => PreviewAsync(db,"Branches",ct);

    public static async Task<string> PreviewAsync(AppDbContext db,string scope,CancellationToken ct,LookupKind? kind=null)
    {
        if (scope == "Customers") return await NextCustomerAsync(db, ct);
        var table=scope switch
        {
            "Branches" or "Customers" or "Suppliers" or "Products" or "Technicians" or "GarageServices" or "ServicePackages" => scope,
            "Lookups" when kind.HasValue && Enum.IsDefined(kind.Value) && Automatic(kind.Value) => scope,
            _ => throw new ArgumentOutOfRangeException(nameof(scope))
        };
        var suffix=table=="Lookups" ? "Lookup"+((int)kind!.Value).ToString(CultureInfo.InvariantCulture) : table;
        var where=table=="Lookups" ? " AND Kind="+((int)kind!.Value).ToString(CultureInfo.InvariantCulture) : "";
        var candidates=await db.Database.SqlQueryRaw<long>("""
            SELECT CONVERT(bigint, CASE WHEN last_used_value IS NULL
                THEN CONVERT(bigint,current_value)
                ELSE CONVERT(bigint,current_value)+CONVERT(bigint,increment) END) AS [Value]
            FROM sys.sequences
            WHERE object_id=OBJECT_ID({0},N'SO') AND is_exhausted=0
            ""","dbo.SeqCode_"+suffix).ToListAsync(ct);
        if(candidates.Count!=1) return "";
        var next=candidates[0];
        while(next>0 && next<=int.MaxValue)
        {
            var code=next.ToString(CultureInfo.InvariantCulture);
            var exists=await db.Database.SqlQueryRaw<int>("SELECT 1 AS [Value] FROM dbo."+table+" WHERE Code={0}"+where,code).AnyAsync(ct);
            if(!exists) return code;
            next++;
        }
        return "";
    }
    public static DocumentSeries NewSeries(int branchId,string code,DocumentKind kind) => new()
    {
        BranchId=branchId,Kind=kind,Prefix=kind==DocumentKind.StockTransfer?"TRF-"+code+"-":code+"-"+((int)kind+1).ToString("D2",CultureInfo.InvariantCulture)+"-",NextNumber=1,Digits=6
    };
    public static string? NextPosCode(string branchCode,IEnumerable<string> existingCodes)
    {
        // Preserve existing terminal identities and reserve old numeric counter suffixes.
        int last=0;
        foreach(var code in existingCodes)
        {
            var suffix=code.Length==branchCode.Length+2 && code.StartsWith(branchCode,StringComparison.OrdinalIgnoreCase)
                ? code[branchCode.Length..] : code.Length<=2 ? code : "";
            if(int.TryParse(suffix,NumberStyles.None,CultureInfo.InvariantCulture,out var number) && number is >=1 and <=99)
                last=Math.Max(last,number);
        }
        return last>=99 || branchCode.Length>22 ? null : branchCode+(last+1).ToString("D2",CultureInfo.InvariantCulture);
    }
    public static void AddBranchDefaults(AppDbContext db,Branch branch)
    {
        db.GeneralPreferences.Add(new GeneralPreferences{BranchId=branch.Id});
        db.DocumentSeries.AddRange(Enum.GetValues<DocumentKind>().Select(kind=>NewSeries(branch.Id,branch.Code,kind)));
        db.PosTerminals.Add(new PosTerminal{BranchId=branch.Id,Code=branch.Code+"01",Name="POS "+branch.Code+"01"});

    }
}
