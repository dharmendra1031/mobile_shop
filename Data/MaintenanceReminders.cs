using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Data;
public static class MaintenanceReminders
{
    public static IQueryable<MaintenancePlanRow> Query(AppDbContext db,int branch)
    {
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        return db.Database.SqlQuery<MaintenancePlanRow>($"""
            SELECT p.JobCardId,j.CustomerId,j.VehicleId,j.Number,c.Name Customer,v.Number Vehicle,v.CurrentKm,
                p.DueDate,p.DueKm,p.Note,p.CompletedJobId,p.CancelledUtc,p.CancellationReason,p.RowVersion,
                CONVERT(bit,CASE WHEN p.CompletedJobId IS NULL AND p.CancelledUtc IS NULL AND
                  (p.DueDate<={today} OR p.DueKm<=v.CurrentKm) THEN 1 ELSE 0 END) IsDue
            FROM dbo.MaintenancePlans p JOIN dbo.JobCards j ON j.Id=p.JobCardId
            JOIN dbo.Customers c ON c.Id=j.CustomerId JOIN dbo.Vehicles v ON v.Id=j.VehicleId
            WHERE j.BranchId={branch}
            """);
    }
}
