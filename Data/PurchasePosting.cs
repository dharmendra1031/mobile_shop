using System.Data;
using System.Text.Json;
using Garage_spare_parts.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Garage_spare_parts.Data;

public class PurchasePosting(AppDbContext db)
{
    public Task<int> SaveAsync(int operation,int branchId,int userId,PurchaseInput input,byte[]? version,CancellationToken ct)=>
        ExecuteAsync("dbo.SavePurchaseDocument",ct,
            Parameter("@Operation",SqlDbType.Int,operation),Parameter("@BranchId",SqlDbType.Int,branchId),
            Parameter("@UserId",SqlDbType.Int,userId),Parameter("@Id",SqlDbType.Int,input.Id),
            Parameter("@Kind",SqlDbType.Int,(int)input.Kind),Parameter("@Token",SqlDbType.UniqueIdentifier,input.Token),
            Parameter("@Version",SqlDbType.Binary,version,8),Parameter("@SupplierId",SqlDbType.Int,input.SupplierId),
            Parameter("@DocumentDate",SqlDbType.Date,input.DocumentDate.ToDateTime(TimeOnly.MinValue)),
            Parameter("@ValidUntil",SqlDbType.Date,input.ValidUntil?.ToDateTime(TimeOnly.MinValue)),
            Parameter("@SupplierReference",SqlDbType.NVarChar,input.SupplierReference?.Trim(),100),
            Parameter("@PaymentTerms",SqlDbType.NVarChar,input.PaymentTerms?.Trim(),100),
            Parameter("@Note",SqlDbType.NVarChar,input.Note?.Trim(),500),
            Parameter("@Lines",SqlDbType.NVarChar,JsonSerializer.Serialize(input.Lines),-1));

    public Task<int> ReceiveAsync(int branchId,int userId,ReceiptInput input,CancellationToken ct)=>
        ExecuteAsync("dbo.PostPurchaseReceipt",ct,
            Parameter("@BranchId",SqlDbType.Int,branchId),Parameter("@UserId",SqlDbType.Int,userId),
            Parameter("@OrderId",SqlDbType.Int,input.OrderId),Parameter("@Token",SqlDbType.UniqueIdentifier,input.Token),
            Parameter("@SupplierReference",SqlDbType.NVarChar,input.SupplierReference?.Trim(),100),
            Parameter("@Note",SqlDbType.NVarChar,input.Note?.Trim(),250),
            Parameter("@Lines",SqlDbType.NVarChar,JsonSerializer.Serialize(input.Lines.Where(x=>x.Quantity>0)),-1));

    public Task<int> InvoiceAsync(int branchId,int userId,PurchaseInvoiceInput input,CancellationToken ct)=>
        ExecuteAsync("dbo.PostPurchaseInvoice",ct,
            Parameter("@BranchId",SqlDbType.Int,branchId),Parameter("@UserId",SqlDbType.Int,userId),
            Parameter("@ReceiptId",SqlDbType.Int,input.ReceiptId),Parameter("@Token",SqlDbType.UniqueIdentifier,input.Token),
            Parameter("@SupplierReference",SqlDbType.NVarChar,input.SupplierReference.Trim(),100),
            Parameter("@InvoiceDate",SqlDbType.Date,input.InvoiceDate.ToDateTime(TimeOnly.MinValue)),
            Parameter("@DueDate",SqlDbType.Date,input.DueDate?.ToDateTime(TimeOnly.MinValue)),
            Amount("@ConfirmedTotal",input.ConfirmedTotal),Parameter("@CreditOverrideReason",SqlDbType.NVarChar,input.CreditOverrideReason?.Trim(),250));

    public Task<int> PayAsync(int branchId,int userId,SupplierPaymentInput input,CancellationToken ct)=>
        ExecuteAsync("dbo.PostSupplierPayment",ct,
            Parameter("@BranchId",SqlDbType.Int,branchId),Parameter("@UserId",SqlDbType.Int,userId),
            Parameter("@InvoiceId",SqlDbType.Int,input.InvoiceId),Parameter("@Token",SqlDbType.UniqueIdentifier,input.Token),
            Parameter("@PaymentTypeId",SqlDbType.Int,input.PaymentTypeId),Amount("@Amount",input.Amount),
            Parameter("@Reference",SqlDbType.NVarChar,input.Reference?.Trim(),100));

    public Task<int> ReturnAsync(int branchId,int userId,int invoiceId,Guid token,string note,CancellationToken ct)=>
        ExecuteAsync("dbo.PostPurchaseReturn",ct,
            Parameter("@BranchId",SqlDbType.Int,branchId),Parameter("@UserId",SqlDbType.Int,userId),
            Parameter("@InvoiceId",SqlDbType.Int,invoiceId),Parameter("@Token",SqlDbType.UniqueIdentifier,token),
            Parameter("@Note",SqlDbType.NVarChar,note.Trim(),250));

    public Task<int> PartialReturnAsync(int branchId,int userId,PurchaseReturnInput input,CancellationToken ct)=>
        ExecuteAsync("dbo.PostPurchaseReturn",ct,Parameter("@BranchId",SqlDbType.Int,branchId),Parameter("@UserId",SqlDbType.Int,userId),
            Parameter("@InvoiceId",SqlDbType.Int,input.InvoiceId),Parameter("@Token",SqlDbType.UniqueIdentifier,input.Token),
            Parameter("@Note",SqlDbType.NVarChar,input.Note.Trim(),250),Parameter("@Lines",SqlDbType.NVarChar,JsonSerializer.Serialize(input.Lines.Where(x=>x.Quantity>0)),-1),
            Amount("@ConfirmedTotal",input.ConfirmedTotal),Amount("@RefundAmount",input.RefundAmount),
            Parameter("@RefundPaymentTypeId",SqlDbType.Int,input.RefundPaymentTypeId),Parameter("@RefundReference",SqlDbType.NVarChar,input.RefundReference?.Trim(),100));

    public Task<int> ReversePaymentAsync(int branchId,int userId,int paymentId,Guid token,string note,CancellationToken ct)=>
        ExecuteAsync("dbo.PostSupplierPayment",ct,
            Parameter("@BranchId",SqlDbType.Int,branchId),Parameter("@UserId",SqlDbType.Int,userId),
            Parameter("@InvoiceId",SqlDbType.Int,0),Parameter("@Token",SqlDbType.UniqueIdentifier,token),
            Parameter("@PaymentTypeId",SqlDbType.Int,0),Amount("@Amount",0),
            Parameter("@Reference",SqlDbType.NVarChar,note.Trim(),100),Parameter("@OriginalId",SqlDbType.Int,paymentId));

    private async Task<int> ExecuteAsync(string procedure,CancellationToken ct,params SqlParameter[] parameters)
    {
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var cmd=db.Database.GetDbConnection().CreateCommand();
            cmd.Transaction=db.Database.CurrentTransaction?.GetDbTransaction();
            cmd.CommandType=CommandType.StoredProcedure;
            cmd.CommandText=procedure;
            cmd.CommandTimeout=30;
            foreach(var parameter in parameters) cmd.Parameters.Add(parameter);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }

    private static SqlParameter Parameter(string name,SqlDbType type,object? value,int size=0)
    {
        var parameter=new SqlParameter(name,type){Value=value??DBNull.Value};
        if(size!=0) parameter.Size=size;
        return parameter;
    }
    private static SqlParameter Amount(string name,decimal value)=>new(name,SqlDbType.Decimal){Precision=28,Scale=9,Value=value};
}
