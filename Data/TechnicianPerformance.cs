using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

public static class TechnicianPerformance
{
    // Closed sessions only, clipped to the selected branch-local date interval.
    public static IQueryable<TechnicianPerformanceRow> Query(AppDbContext db,int branch,DateTime start,DateTime end,int? technicianId=null)
        => db.Database.SqlQuery<TechnicianPerformanceRow>($"""
            SELECT t.Id TechnicianId,t.Code,t.Name,COUNT(DISTINCT w.JobCardId) Jobs,
                COUNT_BIG(*) Sessions,
                SUM(DATEDIFF_BIG(second,CASE WHEN w.StartedUtc<{start} THEN {start} ELSE w.StartedUtc END,
                    CASE WHEN w.EndedUtc>{end} THEN {end} ELSE w.EndedUtc END)) WorkSeconds
            FROM dbo.TechnicianWorkSessions w
            JOIN dbo.JobCards j ON j.Id=w.JobCardId
            JOIN dbo.Technicians t ON t.Id=w.TechnicianId
            WHERE j.BranchId={branch} AND w.EndedUtc IS NOT NULL
                AND w.StartedUtc<{end} AND w.EndedUtc>{start}
                AND ({technicianId} IS NULL OR w.TechnicianId={technicianId})
            GROUP BY t.Id,t.Code,t.Name
            """);
}
