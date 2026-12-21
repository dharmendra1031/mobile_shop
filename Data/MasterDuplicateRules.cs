using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Data;

public static class MasterDuplicateRules
{
    public static IQueryable<Customer> Customers(IQueryable<Customer> rows,int id,string? mobile)=>rows.Where(x=>mobile!=null && x.Id!=id && x.Mobile==mobile);
    public static IQueryable<Supplier> Suppliers(IQueryable<Supplier> rows,int id,string? mobile)=>rows.Where(x=>mobile!=null && x.Id!=id && x.Mobile==mobile);
    public static IQueryable<Technician> Technicians(IQueryable<Technician> rows,int id,string? mobile)=>rows.Where(x=>mobile!=null && x.Id!=id && x.Mobile==mobile);
    public static IQueryable<LookupItem> Lookups(IQueryable<LookupItem> rows,int id,LookupKind kind,int? parent,string name)=>rows.Where(x=>x.Id!=id && x.Kind==kind && x.ParentId==parent && x.Name==name);

    public static async Task<bool> LockAsync(AppDbContext db,string scope,CancellationToken ct)
    {
        if(scope is not ("Customers" or "Suppliers" or "Technicians" or "Branches" or "PosTerminals" or "Lookups" or "GarageServices" or "ServicePackages"))throw new ArgumentException("Unknown master scope.");
        if(db.Database.CurrentTransaction==null)throw new InvalidOperationException("Master validation requires a transaction.");
        var resource="GarageERP:Master:"+scope;
        var result=await db.Database.SqlQuery<int>($"""
            DECLARE @result int;
            EXEC @result=sys.sp_getapplock @Resource={resource},@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
            SELECT @result AS [Value];
            """).ToListAsync(ct);
        return result.Single()>=0;
    }
}
