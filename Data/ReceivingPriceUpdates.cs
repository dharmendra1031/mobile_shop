using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Garage_spare_parts.Data;

public sealed record ReceivingPriceChange(int ProductId, decimal Expected, decimal NewPrice);
public sealed class ReceivingPriceConflict : Exception { }

// Form-only price changes, committed atomically with the existing posting procedure.
public static class ReceivingPriceUpdates
{
    public const decimal Maximum = 999999999m; // Existing POS rate limit.
    public static bool Valid(decimal? price, decimal? expected) =>
        price.HasValue && price.Value>0 && price.Value<=Maximum &&
        price.Value==decimal.Round(price.Value,3) && expected.HasValue &&
        expected.Value>=0 && expected.Value==decimal.Round(expected.Value,3);

    public static async Task<int> PostAsync(AppDbContext db, int userId, string source,
        IReadOnlyList<ReceivingPriceChange> changes, Func<Task<int>> post, CancellationToken ct,bool serializable=false)
    {
        if(changes.Count==0) return await post();
        await using var transaction=serializable
            ?await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct)
            :await db.Database.BeginTransactionAsync(ct);
        var id=await post();
        foreach(var change in changes.OrderBy(x=>x.ProductId))
        {
            var product=await db.Products.AsNoTracking().Where(x=>x.Id==change.ProductId && x.Active)
                .Select(x=>new {x.SellingPrice}).SingleOrDefaultAsync(ct);
            if(product is null || product.SellingPrice!=change.Expected) throw new ReceivingPriceConflict();
            if(change.NewPrice==change.Expected) continue;
            var count=await db.Products.Where(x=>x.Id==change.ProductId && x.Active && x.SellingPrice==change.Expected)
                .ExecuteUpdateAsync(set=>set.SetProperty(x=>x.SellingPrice,change.NewPrice),ct);
            if(count!=1) throw new ReceivingPriceConflict();
            db.AccessAudits.Add(new AccessAudit {ActorId=userId,TargetId=change.ProductId,TargetType="Product",
                Action="Product prices changed",Details=JsonSerializer.Serialize(new {OldSellingPrice=change.Expected,
                    NewSellingPrice=change.NewPrice,Source=source,DocumentId=id}),ChangedUtc=DateTime.UtcNow});
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return id;
    }
}
