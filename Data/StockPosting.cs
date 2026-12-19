using System.Data;
using System.Text.Json;
using Garage_spare_parts.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Garage_spare_parts.Data;

// One atomic SQL posting boundary. Controllers never write to stock tables directly.
public class StockPosting(AppDbContext db)
{
    public async Task<int> PostAsync(int branchId, int userId, StockInput input, int? originalId, CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var cmd = connection.CreateCommand();
            cmd.Transaction=db.Database.CurrentTransaction?.GetDbTransaction();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "dbo.PostStockVoucher";
            cmd.CommandTimeout = 30;
            cmd.Parameters.Add(new SqlParameter("@BranchId", SqlDbType.Int) { Value = branchId });
            cmd.Parameters.Add(new SqlParameter("@UserId", SqlDbType.Int) { Value = userId });
            cmd.Parameters.Add(new SqlParameter("@DestinationId", SqlDbType.Int) { Value = (object?)input.DestinationId ?? DBNull.Value });
            cmd.Parameters.Add(new SqlParameter("@Kind", SqlDbType.Int) { Value = (int)input.Kind });
            cmd.Parameters.Add(new SqlParameter("@Token", SqlDbType.UniqueIdentifier) { Value = input.Token });
            cmd.Parameters.Add(new SqlParameter("@OriginalId", SqlDbType.Int) { Value = (object?)originalId ?? DBNull.Value });
            cmd.Parameters.Add(new SqlParameter("@Note", SqlDbType.NVarChar, 250) { Value = input.Note.Trim() });
            cmd.Parameters.Add(new SqlParameter("@Lines", SqlDbType.NVarChar, -1) { Value = JsonSerializer.Serialize(input.Lines) });
            return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }
}
