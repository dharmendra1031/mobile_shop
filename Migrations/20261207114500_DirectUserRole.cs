using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

public partial class DirectUserRole : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS(SELECT u.UserId FROM dbo.Users u WITH (TABLOCKX,HOLDLOCK)
             LEFT JOIN dbo.UserRoles ur WITH (TABLOCKX,HOLDLOCK) ON ur.UserId=u.UserId
             GROUP BY u.UserId HAVING COUNT(ur.RoleId)<>1)
             THROW 52009,N'Each user must have exactly one role. Review assignments before simplification.',1;
            ALTER TABLE dbo.Users ADD RoleId int NULL;
            EXEC(N'UPDATE u SET RoleId=ur.RoleId FROM dbo.Users u JOIN dbo.UserRoles ur ON ur.UserId=u.UserId;
            ALTER TABLE dbo.Users ALTER COLUMN RoleId int NOT NULL;
            ALTER TABLE dbo.Users ADD CONSTRAINT FK_Users_Roles_RoleId FOREIGN KEY(RoleId) REFERENCES dbo.Roles(RoleId);
            CREATE INDEX IX_Users_RoleId ON dbo.Users(RoleId);');
            """);
        migrationBuilder.Sql("""
            EXEC(N'ALTER PROCEDURE dbo.SavePurchaseDocument
             @Operation int,@BranchId int,@UserId int,@Id int=0,@Kind int=1,@Token uniqueidentifier=NULL,
             @Version binary(8)=NULL,@SupplierId int=NULL,@DocumentDate date=NULL,@ValidUntil date=NULL,
             @SupplierReference nvarchar(100)=NULL,@PaymentTerms nvarchar(100)=NULL,@Note nvarchar(500)=NULL,@Lines nvarchar(max)=NULL
            AS
            BEGIN
             SET NOCOUNT ON; SET XACT_ABORT ON;
             IF @@TRANCOUNT<>0 THROW 51200,''Purchase operation requires its own transaction.'',1;
             IF @Operation IS NULL OR @Operation NOT IN(1,2,3) OR @Id IS NULL OR @Id<0
                THROW 51201,''Invalid purchase operation.'',1;
             SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
             BEGIN TRY
             BEGIN TRANSACTION;
             DECLARE @lock int;
             EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:PurchaseDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
             IF @lock<0 THROW 51202,''Purchase is busy. Retry.'',1;
             DECLARE @vat bit;
             SELECT @vat=Vat FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
             IF @vat IS NULL THROW 51203,''Purchase is disabled.'',1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
                THROW 51204,''User or branch access denied.'',1;
             DECLARE @admin bit=0,@permission nvarchar(40);
             IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
             SET @permission=CASE WHEN @Operation=2 THEN N''Purchase.Approve'' WHEN @Operation=3 OR @Id=0 THEN N''Purchase.Add'' ELSE N''Purchase.Edit'' END;
             IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Purchase.View''),(@permission)) p(Permission)
                WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission))
                THROW 51204,''User or branch access denied.'',1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
                THROW 51204,''User or branch access denied.'',1;
             DECLARE @oldKind int,@oldStatus int,@quoteId int=NULL,@oldVersion binary(8);
             IF @Id<>0
             BEGIN
                SELECT @oldKind=Kind,@oldStatus=Status,@oldVersion=RowVersion,@quoteId=QuoteId FROM dbo.PurchaseDocuments WHERE Id=@Id AND BranchId=@BranchId;
                IF @oldKind IS NULL THROW 51205,''Document not found.'',1;
                IF @Version IS NULL OR @oldVersion<>@Version THROW 51206,''Document changed. Reopen it.'',1;
             END;
             IF @Operation=2
             BEGIN
                IF @Id=0 OR @oldStatus<>0 THROW 51207,''Only drafts can be approved.'',1;
                IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments d JOIN dbo.Suppliers s ON s.Id=d.SupplierId WHERE d.Id=@Id AND s.Active=0)
                   OR EXISTS(SELECT 1 FROM dbo.PurchaseLines l JOIN dbo.Products p ON p.Id=l.ProductId WHERE l.DocumentId=@Id AND (p.Active=0 OR p.UnitId<>l.UnitId OR (@vat=0 AND l.TaxId IS NOT NULL)))
                   THROW 51208,''Inactive supplier, invalid product unit or disabled VAT. Review draft.'',1;
                IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE Id=@Id AND Kind=1 AND ValidUntil<CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())))
                   THROW 51209,''Quotation expired.'',1;
                UPDATE dbo.PurchaseDocuments SET Status=1,ApprovedBy=@UserId,ApprovedUtc=SYSUTCDATETIME() WHERE Id=@Id;
                COMMIT; SELECT @Id; RETURN;
             END;
             IF @Operation=3
             BEGIN
                IF @Id=0 OR @oldKind<>1 OR @oldStatus<>1 OR EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE QuoteId=@Id)
                   THROW 51210,''Only an approved unused quotation can convert.'',1;
                IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE Id=@Id AND ValidUntil<CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())))
                   THROW 51209,''Quotation expired.'',1;
                IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments d JOIN dbo.Suppliers s ON s.Id=d.SupplierId WHERE d.Id=@Id AND s.Active=0)
                   OR EXISTS(SELECT 1 FROM dbo.PurchaseLines l JOIN dbo.Products p ON p.Id=l.ProductId WHERE l.DocumentId=@Id AND (p.Active=0 OR p.UnitId<>l.UnitId OR (@vat=0 AND l.TaxId IS NOT NULL)))
                   THROW 51208,''Inactive supplier, invalid product unit or disabled VAT.'',1;
                SET @quoteId=@Id; SET @Id=0; SET @Kind=2;
                SELECT @SupplierId=SupplierId,@SupplierReference=SupplierReference,@PaymentTerms=PaymentTerms,@Note=Note FROM dbo.PurchaseDocuments WHERE Id=@quoteId;
                SET @DocumentDate=CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())); SET @ValidUntil=NULL;
             END
             ELSE
             BEGIN
                IF @Kind IS NULL OR @Kind NOT IN(1,2) OR (@Id<>0 AND (@oldKind<>@Kind OR @oldStatus<>0))
                   THROW 51207,''Only drafts can be edited.'',1;
                IF @DocumentDate IS NULL OR @DocumentDate<''19000101'' OR (@ValidUntil IS NOT NULL AND (@Kind<>1 OR @ValidUntil<@DocumentDate))
                   THROW 51201,''Invalid document dates.'',1;
                IF NOT EXISTS(SELECT 1 FROM dbo.Suppliers WHERE Id=@SupplierId AND Active=1)
                   THROW 51208,''Select an active supplier.'',1;
                IF @quoteId IS NOT NULL AND NOT EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE Id=@quoteId AND SupplierId=@SupplierId)
                   THROW 51208,''Converted order must retain its quotation supplier.'',1;
             END;
             IF @Id=0
             BEGIN
                IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE RequestToken=@Token)
                   THROW 51211,''Duplicate or invalid purchase request.'',1;
             END;
             DECLARE @items TABLE(ProductId int NULL,Quantity decimal(28,9) NULL,Rate decimal(28,9) NULL,Discount decimal(28,9) NULL,TaxId int NULL);
             DECLARE @calculated TABLE(ProductId int NOT NULL PRIMARY KEY,UnitId int NOT NULL,ProductCode nvarchar(30),ProductName nvarchar(150),ArabicName nvarchar(150),UnitCode nvarchar(30),Quantity decimal(18,3),Rate decimal(18,3),Discount decimal(18,3),TaxId int NULL,TaxRate decimal(7,3),NetAmount decimal(18,3),TaxAmount decimal(18,3),Total decimal(18,3));
             IF @Operation=3
                INSERT @calculated SELECT ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,Total FROM dbo.PurchaseLines WHERE DocumentId=@quoteId;
             ELSE
             BEGIN
                IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51212,''Invalid purchase lines.'',1;
                INSERT @items SELECT ProductId,Quantity,Rate,Discount,TaxId FROM OPENJSON(@Lines)
                   WITH(ProductId int ''$.ProductId'',Quantity decimal(28,9) ''$.Quantity'',Rate decimal(28,9) ''$.Rate'',Discount decimal(28,9) ''$.Discount'',TaxId int ''$.TaxId'');
                IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
                   OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Rate IS NULL OR Discount IS NULL OR Quantity<=0 OR Rate<0 OR Discount<0 OR Quantity>999999999 OR Rate>999999999 OR Discount>999999999999 OR Quantity<>ROUND(Quantity,3) OR Rate<>ROUND(Rate,3) OR Discount<>ROUND(Discount,3))
                   THROW 51212,''Enter unique products and valid three-decimal quantities and amounts.'',1;
                IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND p.Active=1 LEFT JOIN dbo.Lookups u ON u.Id=p.UnitId AND u.Kind=5 AND u.Active=1
                   LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId AND t.Kind=2 AND t.Active=1 AND t.Rate BETWEEN 0 AND 100
                   WHERE p.Id IS NULL OR u.Id IS NULL OR (i.TaxId IS NOT NULL AND (@vat=0 OR t.Id IS NULL)))
                   THROW 51208,''Invalid product, unit or tax selection.'',1;
                IF EXISTS(SELECT 1 FROM @items WHERE Discount>ROUND(CONVERT(decimal(18,3),Quantity)*CONVERT(decimal(18,3),Rate),3))
                   THROW 51212,''Discount exceeds line amount.'',1;
                INSERT @calculated
                SELECT p.Id,p.UnitId,p.Code,p.Name,p.ArabicName,u.Code,i.Quantity,i.Rate,i.Discount,i.TaxId,COALESCE(t.Rate,0),n.Amount,v.Amount,n.Amount+v.Amount
                FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId JOIN dbo.Lookups u ON u.Id=p.UnitId LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId
                CROSS APPLY (SELECT CONVERT(decimal(18,3),ROUND(CONVERT(decimal(18,3),i.Quantity)*CONVERT(decimal(18,3),i.Rate),3)-i.Discount) Amount) n
                CROSS APPLY (SELECT CONVERT(decimal(18,3),ROUND(n.Amount*COALESCE(t.Rate,0)/100,3)) Amount) v;
             END;
             IF NOT EXISTS(SELECT 1 FROM @calculated) THROW 51212,''Purchase lines missing.'',1;
             IF (SELECT SUM(CONVERT(decimal(38,3),Total)) FROM @calculated)>999999999999999.999 THROW 51212,''Document total exceeds supported range.'',1;
             IF @Id=0
             BEGIN
                DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
                SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=@Kind;
                IF @next IS NULL OR @next>=999999999 THROW 51213,''Configure purchase document numbering.'',1;
                SET @text=CONVERT(nvarchar(10),@next);
                SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
                UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=@Kind;
                INSERT dbo.PurchaseDocuments(BranchId,SupplierId,Kind,Number,Status,QuoteId,RequestToken,DocumentDate,ValidUntil,SupplierReference,PaymentTerms,Note,CreatedBy,CreatedUtc)
                VALUES(@BranchId,@SupplierId,@Kind,@number,0,@quoteId,@Token,@DocumentDate,@ValidUntil,@SupplierReference,@PaymentTerms,@Note,@UserId,SYSUTCDATETIME());
                SET @Id=CONVERT(int,SCOPE_IDENTITY());
             END
             ELSE
             BEGIN
                UPDATE dbo.PurchaseDocuments SET SupplierId=@SupplierId,DocumentDate=@DocumentDate,ValidUntil=@ValidUntil,SupplierReference=@SupplierReference,PaymentTerms=@PaymentTerms,Note=@Note,ModifiedBy=@UserId,ModifiedUtc=SYSUTCDATETIME() WHERE Id=@Id;
                DELETE dbo.PurchaseLines WHERE DocumentId=@Id;
             END;
             INSERT dbo.PurchaseLines(DocumentId,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,Total)
             SELECT @Id,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,Total FROM @calculated;
             COMMIT; SELECT @Id;
             END TRY
             BEGIN CATCH
             IF XACT_STATE()<>0 ROLLBACK;
             THROW;
             END CATCH;
            END');
            """);
        migrationBuilder.Sql("""
            EXEC(N'ALTER PROCEDURE dbo.PostStockVoucherCore
             @BranchId int, @DestinationId int=NULL, @Kind int, @UserId int,
             @Token uniqueidentifier, @Note nvarchar(250), @Lines nvarchar(max), @OriginalId int=NULL, @ReceiptId int=NULL, @VoucherId int OUTPUT, @ReturnId int=NULL, @SaleId int=NULL, @SalesReturnId int=NULL
            AS
            BEGIN
             SET NOCOUNT ON; SET XACT_ABORT ON;
             IF @@TRANCOUNT=0 THROW 51000,''Stock core requires a caller transaction.'',1;
             IF @Kind IS NULL OR @Kind NOT BETWEEN 1 AND 8 OR @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000''
                OR NULLIF(LTRIM(RTRIM(@Note)),N'''') IS NULL THROW 51001,''Invalid stock voucher.'',1;
            
             DECLARE @lock int;
             EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'', @LockMode=''Exclusive'', @LockOwner=''Transaction'', @LockTimeout=10000;
             IF @lock<0 THROW 51002,''Stock is busy. Retry.'',1;
             DECLARE @negative bit;
             SELECT @negative=NegativeStock FROM dbo.ModuleSettings WHERE Id=1 AND Inventory=1 AND SpareParts=1;
             IF @negative IS NULL THROW 51003,''Inventory is disabled.'',1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
                THROW 51004,''User is not active.'',1;
             DECLARE @admin bit=0;
             IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
             IF @SalesReturnId IS NOT NULL
             BEGIN
                IF @Kind<>2 OR @OriginalId IS NOT NULL OR @ReceiptId IS NOT NULL OR @ReturnId IS NOT NULL OR @SaleId IS NOT NULL OR @DestinationId IS NOT NULL
                   OR NOT EXISTS(SELECT 1 FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId
                   WHERE r.Id=@SalesReturnId AND r.BranchId=@BranchId AND r.UserId=@UserId AND r.RequestToken=@Token
                   AND r.StockVoucherId IS NULL AND i.InventoryEnabled=1 AND i.StockVoucherId IS NOT NULL)
                   THROW 51001,''Invalid sales return source.'',1;
                IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1)
                   THROW 51003,''Sales is disabled.'',1;
                IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Sales.View''),(N''Sales.Post''),(N''Sales.Reverse'')) p(Permission)
                   WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
                   WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission))
                   THROW 51004,''Sales return permission denied.'',1;
                IF EXISTS(SELECT 1 FROM dbo.SalesReturns r JOIN dbo.SalesLines l ON l.InvoiceId=r.InvoiceId
                   JOIN dbo.Products p ON p.Id=l.ProductId WHERE r.Id=@SalesReturnId AND l.UnitId<>p.UnitId)
                   THROW 51009,''Return unit differs from original stock unit.'',1;
                SET @Lines=(SELECT l.ProductId,l.Quantity FROM dbo.SalesReturns r JOIN dbo.SalesLines l ON l.InvoiceId=r.InvoiceId
                   WHERE r.Id=@SalesReturnId FOR JSON PATH);
             END
             ELSE IF @SaleId IS NOT NULL
             BEGIN
                IF @Kind<>3 OR @OriginalId IS NOT NULL OR @ReceiptId IS NOT NULL OR @ReturnId IS NOT NULL OR @DestinationId IS NOT NULL
                   OR NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE Id=@SaleId AND BranchId=@BranchId AND UserId=@UserId
                   AND RequestToken=@Token AND StockVoucherId IS NULL AND InventoryEnabled=1)
                   THROW 51001,''Invalid sales source.'',1;
                IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1)
                   THROW 51003,''Sales is disabled.'',1;
                IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Sales.View''),(N''Sales.Add''),(N''Sales.Post'')) p(Permission)
                   WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
                   WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission))
                   THROW 51004,''Sales permission denied.'',1;
                SET @Lines=(SELECT ProductId,Quantity FROM dbo.SalesLines WHERE InvoiceId=@SaleId FOR JSON PATH);
             END
             ELSE IF @ReturnId IS NOT NULL
             BEGIN
                IF @Kind<>8 OR @ReceiptId IS NOT NULL OR @DestinationId IS NOT NULL OR NOT EXISTS(
                   SELECT 1 FROM dbo.PurchaseReturns r JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId
                   JOIN dbo.PurchaseReceipts gr ON gr.Id=i.ReceiptId
                   WHERE r.Id=@ReturnId AND r.BranchId=@BranchId AND r.UserId=@UserId AND r.RequestToken=@Token
                   AND r.StockVoucherId IS NULL AND gr.InventoryEnabled=1 AND gr.StockVoucherId=@OriginalId)
                   THROW 51001,''Invalid purchase return source.'',1;
                IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,''Purchase is disabled.'',1;
                IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Post''),(N''Purchase.Reverse'')) required(Permission)
                   WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
                   THROW 51004,''Purchase return permission denied.'',1;
             END
             ELSE IF @ReceiptId IS NOT NULL
             BEGIN
                IF @Kind<>2 OR @OriginalId IS NOT NULL OR @DestinationId IS NOT NULL OR NOT EXISTS(
                   SELECT 1 FROM dbo.PurchaseReceipts WHERE Id=@ReceiptId AND BranchId=@BranchId AND UserId=@UserId AND RequestToken=@Token AND InventoryEnabled=1 AND StockVoucherId IS NULL)
                   THROW 51001,''Invalid receipt source.'',1;
                IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,''Purchase is disabled.'',1;
                IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Receive'')) required(Permission)
                   WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
                   THROW 51004,''Purchase receipt permission denied.'',1;
                SET @Lines=(SELECT l.ProductId,rl.Quantity FROM dbo.PurchaseReceiptLines rl JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId WHERE rl.ReceiptId=@ReceiptId FOR JSON PATH);
             END
             ELSE IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Inventory.View''),(N''Inventory.Post''),(CASE WHEN @Kind=8 THEN N''Inventory.Reverse'' ELSE N''Inventory.Add'' END)) required(Permission)
             WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
                THROW 51004,''Stock permission denied.'',1;
             IF EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE RequestToken=@Token) THROW 51005,''This request was already posted. Check history.'',1;
             DECLARE @delta TABLE(BranchId int NOT NULL, ProductId int NOT NULL, UnitId int NOT NULL, Quantity decimal(18,3) NOT NULL, PRIMARY KEY(BranchId,ProductId));
             IF @Kind=8
             BEGIN
               SET @DestinationId=NULL;
               IF NOT EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND BranchId=@BranchId AND Kind<>8) OR EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE OriginalId=@OriginalId) OR (@ReturnId IS NULL AND EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE StockVoucherId=@OriginalId)) OR EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE StockVoucherId=@OriginalId)
                  THROW 51006,''Voucher cannot be reversed.'',1;
               SELECT @DestinationId=DestinationId FROM dbo.StockVouchers WHERE Id=@OriginalId;
               INSERT @delta SELECT BranchId,ProductId,UnitId,-Quantity FROM dbo.StockMovements WHERE VoucherId=@OriginalId;
             END
             ELSE
             BEGIN
               IF @OriginalId IS NOT NULL OR (@Kind=7 AND (@DestinationId IS NULL OR @DestinationId=@BranchId)) OR (@Kind<>7 AND @DestinationId IS NOT NULL)
                  THROW 51001,''Invalid stock voucher.'',1;
               IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51001,''Invalid stock voucher.'',1;
               DECLARE @items TABLE(ProductId int NULL, Quantity decimal(38,10) NULL);
               INSERT @items SELECT ProductId,Quantity FROM OPENJSON(@Lines) WITH(ProductId int ''$.ProductId'', Quantity decimal(38,10) ''$.Quantity'');
               IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999999999.999 OR Quantity<>ROUND(Quantity,3)) OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
                  THROW 51007,''Enter unique active products and positive quantities with up to three decimals.'',1;
               IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND (p.Active=1 OR @SalesReturnId IS NOT NULL) WHERE p.Id IS NULL)
                  THROW 51007,''Enter unique active products and positive quantities with up to three decimals.'',1;
               IF @Kind=1 AND EXISTS(SELECT 1 FROM @items i JOIN dbo.StockBalances b ON b.ProductId=i.ProductId AND b.BranchId=@BranchId)
                  THROW 51008,''Opening stock is allowed before the first stock movement only.'',1;
               INSERT @delta SELECT @BranchId,p.Id,p.UnitId,CONVERT(decimal(18,3),CASE WHEN @Kind IN(3,5,6,7) THEN -i.Quantity ELSE i.Quantity END)
                  FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId;
               IF @Kind=7 INSERT @delta SELECT @DestinationId,ProductId,UnitId,-Quantity FROM @delta WHERE BranchId=@BranchId;
             END;
             IF NOT EXISTS(SELECT 1 FROM @delta) THROW 51001,''Invalid stock voucher.'',1;
             IF EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.Branches b ON b.Id=d.BranchId AND b.Active=1 WHERE b.Id IS NULL OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=d.BranchId)))
                THROW 51004,''Branch access denied.'',1;
             IF EXISTS(SELECT 1 FROM @delta d JOIN dbo.StockBalances b ON b.ProductId=d.ProductId WHERE b.UnitId<>d.UnitId)
                THROW 51009,''Product unit does not match existing stock.'',1;
             IF @negative=0 AND EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId WHERE COALESCE(b.Quantity,0)+d.Quantity<0)
                THROW 51010,''Insufficient available stock.'',1;
             DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
             SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=0;
             IF @next IS NULL OR @next>=999999999 THROW 51011,''Configure available stock document numbering.'',1;
             SET @text=CONVERT(nvarchar(10),@next);
             SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
             UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=0;
             INSERT dbo.StockVouchers(BranchId,DestinationId,Kind,Number,RequestToken,OriginalId,Note,UserId,PostedUtc)
             VALUES(@BranchId,@DestinationId,@Kind,@number,@Token,@OriginalId,@Note,@UserId,SYSUTCDATETIME());
             DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
             UPDATE b SET Quantity=b.Quantity+d.Quantity FROM dbo.StockBalances b JOIN @delta d ON d.BranchId=b.BranchId AND d.ProductId=b.ProductId;
             INSERT dbo.StockBalances(BranchId,ProductId,UnitId,Quantity)
             SELECT d.BranchId,d.ProductId,d.UnitId,d.Quantity FROM @delta d WHERE NOT EXISTS(SELECT 1 FROM dbo.StockBalances b WHERE b.BranchId=d.BranchId AND b.ProductId=d.ProductId);
             INSERT dbo.StockMovements(VoucherId,BranchId,ProductId,UnitId,Quantity) SELECT @id,BranchId,ProductId,UnitId,Quantity FROM @delta;
             SET @VoucherId=@id;
            END');
            """);
        migrationBuilder.Sql("""
            EXEC(N'ALTER PROCEDURE dbo.PostPurchaseReceipt
             @BranchId int,@UserId int,@OrderId int,@Token uniqueidentifier,@SupplierReference nvarchar(100)=NULL,@Note nvarchar(250)=NULL,@Lines nvarchar(max)
            AS
            BEGIN
             SET NOCOUNT ON; SET XACT_ABORT ON;
             IF @@TRANCOUNT<>0 THROW 51300,''Receipt requires its own transaction.'',1;
             IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR COALESCE(ISJSON(@Lines),0)<>1 THROW 51301,''Invalid receipt request.'',1;
             SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
             BEGIN TRY
             BEGIN TRANSACTION;
             -- Global order for integrated receipt: stock lock before purchasing lock.
             DECLARE @lock int;
             EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
             IF @lock<0 THROW 51302,''Stock is busy. Retry.'',1;
             EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:PurchaseDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
             IF @lock<0 THROW 51302,''Purchase is busy. Retry.'',1;
             DECLARE @inventory bit;
             SELECT @inventory=Inventory FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
             IF @inventory IS NULL THROW 51303,''Purchase is disabled.'',1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
                THROW 51304,''User or branch access denied.'',1;
             DECLARE @admin bit=0;
             IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
             IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Receive'')) p(Permission)
                WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission))
                THROW 51304,''Receipt permission denied.'',1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
                THROW 51304,''Branch access denied.'',1;
             IF EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE RequestToken=@Token) THROW 51305,''Already received. Check receipt history.'',1;
             IF NOT EXISTS(SELECT 1 FROM dbo.PurchaseDocuments d JOIN dbo.Suppliers s ON s.Id=d.SupplierId WHERE d.Id=@OrderId AND d.BranchId=@BranchId AND d.Kind=2 AND d.Status=1 AND s.Active=1)
                THROW 51306,''Select an approved purchase order with active supplier in this branch.'',1;
             DECLARE @items TABLE(OrderLineId int NULL,Quantity decimal(28,9) NULL);
             INSERT @items SELECT OrderLineId,Quantity FROM OPENJSON(@Lines) WITH(OrderLineId int ''$.OrderLineId'',Quantity decimal(28,9) ''$.Quantity'');
             IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT OrderLineId FROM @items GROUP BY OrderLineId HAVING COUNT(*)>1)
                OR EXISTS(SELECT 1 FROM @items WHERE OrderLineId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999 OR Quantity<>ROUND(Quantity,3))
                THROW 51307,''Enter unique order lines and positive quantities with three decimals.'',1;
             IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.PurchaseLines l ON l.Id=i.OrderLineId AND l.DocumentId=@OrderId
                LEFT JOIN dbo.Products p ON p.Id=l.ProductId AND p.Active=1 AND p.UnitId=l.UnitId
                LEFT JOIN dbo.Lookups u ON u.Id=l.UnitId AND u.Kind=5 AND u.Active=1
                WHERE l.Id IS NULL OR p.Id IS NULL OR u.Id IS NULL)
                THROW 51307,''Invalid order product or changed unit.'',1;
             IF EXISTS(SELECT 1 FROM @items i JOIN dbo.PurchaseLines l ON l.Id=i.OrderLineId
                WHERE i.Quantity>l.Quantity-COALESCE((SELECT CONVERT(decimal(18,3),SUM(r.Quantity)) FROM dbo.PurchaseReceiptLines r WHERE r.OrderLineId=l.Id),0))
                THROW 51308,''Receipt exceeds outstanding order quantity.'',1;
             DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
             SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=3;
             IF @next IS NULL OR @next>=999999999 THROW 51309,''Configure receipt numbering.'',1;
             SET @text=CONVERT(nvarchar(10),@next);
             SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
             UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=3;
             INSERT dbo.PurchaseReceipts(BranchId,OrderId,Number,RequestToken,SupplierReference,Note,InventoryEnabled,UserId,PostedUtc)
             VALUES(@BranchId,@OrderId,@number,@Token,@SupplierReference,@Note,@inventory,@UserId,SYSUTCDATETIME());
             DECLARE @id int=CONVERT(int,SCOPE_IDENTITY()),@stock int,@stockNote nvarchar(250)=N''GRN ''+@number;
             INSERT dbo.PurchaseReceiptLines(ReceiptId,OrderLineId,Quantity)
             SELECT @id,OrderLineId,Quantity FROM @items;
             IF @inventory=1
             BEGIN
                EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=2,@UserId=@UserId,@Token=@Token,@Note=@stockNote,@Lines=NULL,@ReceiptId=@id,@VoucherId=@stock OUTPUT;
                IF @stock IS NULL THROW 51310,''Stock receipt did not post.'',1;
                UPDATE dbo.PurchaseReceipts SET StockVoucherId=@stock WHERE Id=@id;
             END;
             COMMIT;
             SELECT @id;
             END TRY
             BEGIN CATCH
             IF XACT_STATE()<>0 ROLLBACK;
             THROW;
             END CATCH;
            END');
            """);
        migrationBuilder.Sql("""
            EXEC(N'ALTER PROCEDURE dbo.PostPurchaseInvoice
             @BranchId int,@UserId int,@ReceiptId int,@Token uniqueidentifier,@SupplierReference nvarchar(100),
             @InvoiceDate date,@DueDate date=NULL,@ConfirmedTotal decimal(28,9)
            AS
            BEGIN
             SET NOCOUNT ON; SET XACT_ABORT ON;
             IF @@TRANCOUNT<>0 THROW 51400,''Invoice requires its own transaction.'',1;
             SET @SupplierReference=LTRIM(RTRIM(@SupplierReference));
             IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR NULLIF(@SupplierReference,N'''') IS NULL OR @InvoiceDate IS NULL
             OR @InvoiceDate<''19000101'' OR @InvoiceDate>CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())) OR (@DueDate IS NOT NULL AND @DueDate<@InvoiceDate)
             OR @ConfirmedTotal IS NULL OR @ConfirmedTotal<0 OR @ConfirmedTotal>999999999999999.999 OR @ConfirmedTotal<>ROUND(@ConfirmedTotal,3)
             THROW 51401,''Check supplier invoice reference, date and total.'',1;
             SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
             BEGIN TRY
             BEGIN TRANSACTION;
             DECLARE @lock int;
             EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:PurchaseDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
             IF @lock<0 THROW 51402,''Purchase is busy. Retry.'',1;
             DECLARE @vat bit;
             SELECT @vat=Vat FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
             IF @vat IS NULL THROW 51403,''Purchase is disabled.'',1;
             DECLARE @admin bit=0;
             IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
             OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
             OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Post'')) p(Permission)
             WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
             THROW 51404,''User, branch or invoice permission denied.'',1;
             DECLARE @supplier int;
             SELECT @supplier=d.SupplierId FROM dbo.PurchaseReceipts r JOIN dbo.PurchaseDocuments d ON d.Id=r.OrderId
             JOIN dbo.Suppliers s ON s.Id=d.SupplierId AND s.Active=1 WHERE r.Id=@ReceiptId AND r.BranchId=@BranchId AND d.BranchId=@BranchId AND d.Kind=2 AND d.Status=1;
             IF @supplier IS NULL THROW 51405,''Select a posted receipt for an active supplier in this branch.'',1;
             IF EXISTS(SELECT 1 FROM dbo.PurchaseInvoices WHERE ReceiptId=@ReceiptId OR RequestToken=@Token OR (SupplierId=@supplier AND SupplierReference=@SupplierReference))
             THROW 51406,''Receipt or supplier invoice already posted.'',1;
             IF @vat=0 AND EXISTS(SELECT 1 FROM dbo.PurchaseReceiptLines r JOIN dbo.PurchaseLines l ON l.Id=r.OrderLineId WHERE r.ReceiptId=@ReceiptId AND l.TaxId IS NOT NULL)
             THROW 51407,''VAT is disabled. Review the approved purchase.'',1;
             DECLARE @amounts TABLE(OrderLineId int PRIMARY KEY,NetAmount decimal(18,3),TaxAmount decimal(18,3));
             INSERT @amounts SELECT OrderLineId,NetAmount,TaxAmount FROM dbo.PurchaseInvoiceAmounts(@ReceiptId);
             DECLARE @total decimal(18,3)=(SELECT SUM(NetAmount+TaxAmount) FROM @amounts);
             IF @total IS NULL OR @total<>@ConfirmedTotal THROW 51408,''Supplier invoice total does not match approved receipt allocation.'',1;
             DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
             SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=4;
             IF @next IS NULL OR @next>=999999999 THROW 51409,''Configure invoice numbering.'',1;
             SET @text=CONVERT(nvarchar(10),@next);
             SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
             UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=4;
             INSERT dbo.PurchaseInvoices(ReceiptId,BranchId,SupplierId,Number,SupplierReference,InvoiceDate,DueDate,RequestToken,UserId,PostedUtc)
             VALUES(@ReceiptId,@BranchId,@supplier,@number,@SupplierReference,@InvoiceDate,@DueDate,@Token,@UserId,SYSUTCDATETIME());
             DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
             INSERT dbo.PurchaseInvoiceLines(InvoiceId,OrderLineId,NetAmount,TaxAmount) SELECT @id,OrderLineId,NetAmount,TaxAmount FROM @amounts;
             COMMIT; SELECT @id;
             END TRY
             BEGIN CATCH
             IF XACT_STATE()<>0 ROLLBACK;
             THROW;
             END CATCH;
            END');
            """);
        migrationBuilder.Sql("""
            EXEC(N'ALTER PROCEDURE dbo.PostSupplierPayment
             @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@PaymentTypeId int,@Amount decimal(28,9),@Reference nvarchar(100)=NULL,@OriginalId int=NULL
            AS
            BEGIN
             SET NOCOUNT ON; SET XACT_ABORT ON;
             IF @@TRANCOUNT<>0 THROW 51400,''Payment requires its own transaction.'',1;
             IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR (@OriginalId IS NULL AND (@Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)))
             OR (@OriginalId IS NOT NULL AND (@OriginalId<=0 OR NULLIF(LTRIM(RTRIM(@Reference)),N'''') IS NULL))
             THROW 51401,''Enter a positive three-decimal payment.'',1;
             SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
             BEGIN TRY
             BEGIN TRANSACTION;
             DECLARE @lock int;
             EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:PurchaseDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
             IF @lock<0 THROW 51402,''Purchase is busy. Retry.'',1;
             IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1 AND Accounting=1)
             THROW 51403,''Supplier accounting is disabled.'',1;
             DECLARE @admin bit=0;
             IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
             OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
             OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''SupplierAccounts.View''),(N''SupplierAccounts.Post''),(CASE WHEN @OriginalId IS NULL THEN N''SupplierAccounts.Post'' ELSE N''SupplierAccounts.Reverse'' END)) p(Permission)
             WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
             THROW 51404,''User, branch or payment permission denied.'',1;
             IF @OriginalId IS NOT NULL
             BEGIN
                SET @InvoiceId=NULL;
                SELECT @InvoiceId=InvoiceId,@PaymentTypeId=PaymentTypeId,@Amount=Amount
                FROM dbo.SupplierPayments WHERE Id=@OriginalId AND BranchId=@BranchId AND OriginalId IS NULL;
                IF @InvoiceId IS NULL OR EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE OriginalId=@OriginalId)
                   THROW 51411,''Payment cannot be reversed.'',1;
             END;
             IF NOT EXISTS(SELECT 1 FROM dbo.PurchaseInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId)
             THROW 51405,''Invoice not found in this branch.'',1;
             IF EXISTS(SELECT 1 FROM dbo.PurchaseReturns WHERE InvoiceId=@InvoiceId) THROW 51412,''Returned invoice cannot be paid.'',1;
             IF EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE RequestToken=@Token) THROW 51406,''Payment already posted.'',1;
             IF @OriginalId IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N''CREDIT'')
             THROW 51407,''Select an active non-credit payment type.'',1;
             DECLARE @total decimal(18,3)=(SELECT SUM(NetAmount+TaxAmount) FROM dbo.PurchaseInvoiceLines WHERE InvoiceId=@InvoiceId),
             @paid decimal(18,3)=(SELECT COALESCE(SUM(CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END),0) FROM dbo.SupplierPayments WHERE InvoiceId=@InvoiceId);
             IF @total IS NULL OR (@OriginalId IS NULL AND @Amount>@total-@paid) OR (@OriginalId IS NOT NULL AND @Amount>@paid) THROW 51408,''Payment exceeds outstanding invoice amount.'',1;
             DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
             SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=10;
             IF @next IS NULL OR @next>=999999999 THROW 51409,''Configure payment numbering.'',1;
             SET @text=CONVERT(nvarchar(10),@next);
             SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
             UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=10;
             INSERT dbo.SupplierPayments(InvoiceId,BranchId,Number,PaymentTypeId,Amount,Reference,RequestToken,UserId,PostedUtc,OriginalId)
             VALUES(@InvoiceId,@BranchId,@number,@PaymentTypeId,@Amount,NULLIF(LTRIM(RTRIM(@Reference)),N''''),@Token,@UserId,SYSUTCDATETIME(),@OriginalId);
             DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
             COMMIT; SELECT @id;
             END TRY
             BEGIN CATCH
             IF XACT_STATE()<>0 ROLLBACK;
             THROW;
             END CATCH;
            END');
            """);
        migrationBuilder.Sql("""
            EXEC(N'ALTER PROCEDURE dbo.PostPurchaseReturn
             @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@Note nvarchar(250)
            AS
            BEGIN
             SET NOCOUNT ON; SET XACT_ABORT ON;
             IF @@TRANCOUNT<>0 THROW 51500,''Return requires its own transaction.'',1;
             IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR NULLIF(LTRIM(RTRIM(@Note)),N'''') IS NULL
             THROW 51501,''Return reason required.'',1;
             SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
             BEGIN TRY
             BEGIN TRANSACTION;
             DECLARE @lock int;
             EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
             IF @lock<0 THROW 51502,''Stock is busy. Retry.'',1;
             EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:PurchaseDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
             IF @lock<0 THROW 51502,''Purchase is busy. Retry.'',1;
             DECLARE @inventory bit;
             SELECT @inventory=Inventory FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
             IF @inventory IS NULL THROW 51503,''Purchase is disabled.'',1;
             DECLARE @admin bit=0;
             IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
             OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
             OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Post''),(N''Purchase.Reverse'')) p(Permission)
             WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
             THROW 51504,''User, branch or return permission denied.'',1;
             DECLARE @originalStock int,@hadInventory bit;
             SELECT @originalStock=r.StockVoucherId,@hadInventory=r.InventoryEnabled
             FROM dbo.PurchaseInvoices i JOIN dbo.PurchaseReceipts r ON r.Id=i.ReceiptId
             WHERE i.Id=@InvoiceId AND i.BranchId=@BranchId AND r.BranchId=@BranchId;
             IF @hadInventory IS NULL THROW 51505,''Invoice not found in this branch.'',1;
             IF EXISTS(SELECT 1 FROM dbo.PurchaseReturns WHERE InvoiceId=@InvoiceId OR RequestToken=@Token)
             THROW 51506,''Purchase return already posted.'',1;
             IF (SELECT COALESCE(SUM(CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END),0) FROM dbo.SupplierPayments WHERE InvoiceId=@InvoiceId)<>0
             THROW 51507,''Invoice has payments. Correct actual payments before a full return.'',1;
             IF @hadInventory=1 AND (@inventory=0 OR @originalStock IS NULL)
             THROW 51508,''Original receipt stock must be available for linked return.'',1;
             DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
             SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=5;
             IF @next IS NULL OR @next>=999999999 THROW 51509,''Configure purchase return numbering.'',1;
             SET @text=CONVERT(nvarchar(10),@next);
             SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
             UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=5;
             INSERT dbo.PurchaseReturns(InvoiceId,BranchId,Number,RequestToken,Note,UserId,PostedUtc)
             VALUES(@InvoiceId,@BranchId,@number,@Token,LTRIM(RTRIM(@Note)),@UserId,SYSUTCDATETIME());
             DECLARE @id int=CONVERT(int,SCOPE_IDENTITY()),@stock int,@stockNote nvarchar(250)=N''Purchase return ''+@number;
             IF @hadInventory=1
             BEGIN
                EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=8,@UserId=@UserId,@Token=@Token,@Note=@stockNote,@Lines=NULL,@OriginalId=@originalStock,@ReturnId=@id,@VoucherId=@stock OUTPUT;
                IF @stock IS NULL THROW 51510,''Return stock did not post.'',1;
                UPDATE dbo.PurchaseReturns SET StockVoucherId=@stock WHERE Id=@id;
             END;
             COMMIT; SELECT @id;
             END TRY
             BEGIN CATCH
             IF XACT_STATE()<>0 ROLLBACK;
             THROW;
             END CATCH;
            END');
            """);
        migrationBuilder.Sql("""
            EXEC(N'ALTER PROCEDURE dbo.PostExpense
             @BranchId int,@UserId int,@Token uniqueidentifier,@ExpenseDate date,
             @CategoryId int=NULL,@PaymentTypeId int=NULL,@Amount decimal(28,9)=NULL,
             @Note nvarchar(250),@OriginalId int=NULL
            AS
            BEGIN
             SET NOCOUNT ON; SET XACT_ABORT ON;
             IF @@TRANCOUNT<>0 THROW 51600,''Expense requires its own transaction.'',1;
             IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000''
             OR @ExpenseDate IS NULL OR @ExpenseDate<''19000101'' OR @ExpenseDate>CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME()))
             OR NULLIF(LTRIM(RTRIM(@Note)),N'''') IS NULL
             THROW 51601,''Check expense date and description.'',1;
             SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
             BEGIN TRY
             BEGIN TRANSACTION;
             DECLARE @lock int;
             EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:Expenses'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
             IF @lock<0 THROW 51602,''Expenses busy. Retry.'',1;
             IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Accounting=1 AND (Garage=1 OR SpareParts=1))
             THROW 51603,''Expense accounting disabled.'',1;
             DECLARE @admin bit=0;
             IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
             OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
             OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Expenses.View''),(N''Expenses.Post''),(CASE WHEN @OriginalId IS NULL THEN N''Expenses.Add'' ELSE N''Expenses.Reverse'' END)) p(Permission)
             WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
             THROW 51604,''User or branch access denied.'',1;
             IF EXISTS(SELECT 1 FROM dbo.Expenses WHERE RequestToken=@Token) THROW 51605,''Expense already posted.'',1;
             IF @OriginalId IS NULL
             BEGIN
               IF @Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)
               OR NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@CategoryId AND Kind=4 AND Active=1)
               OR NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N''CREDIT'')
                 THROW 51606,''Check category, payment type and amount.'',1;
             END
             ELSE
             BEGIN
               SET @Amount=NULL;
               DECLARE @originalDate date;
               SELECT @CategoryId=CategoryId,@PaymentTypeId=PaymentTypeId,@Amount=Amount,@originalDate=ExpenseDate
               FROM dbo.Expenses WHERE Id=@OriginalId AND BranchId=@BranchId AND OriginalId IS NULL;
               IF @Amount IS NULL OR @ExpenseDate<@originalDate OR EXISTS(SELECT 1 FROM dbo.Expenses WHERE OriginalId=@OriginalId)
                 THROW 51607,''Expense cannot be reversed.'',1;
             END;
             DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10);
             SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=11;
             IF @next IS NULL OR @next>=999999999 THROW 51608,''Configure expense numbering.'',1;
             SET @value=CONVERT(nvarchar(10),@next);
             SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
             UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=11;
             INSERT dbo.Expenses(BranchId,Number,CategoryId,PaymentTypeId,ExpenseDate,Amount,Note,UserId,PostedUtc,RequestToken,OriginalId)
             VALUES(@BranchId,@number,@CategoryId,@PaymentTypeId,@ExpenseDate,@Amount,LTRIM(RTRIM(@Note)),@UserId,SYSUTCDATETIME(),@Token,@OriginalId);
             COMMIT;
             END TRY
             BEGIN CATCH
             IF XACT_STATE()<>0 ROLLBACK;
             THROW;
             END CATCH;
            END');
            """);
        migrationBuilder.Sql("""
            EXEC(N'ALTER PROCEDURE dbo.PostSalesInvoice
             @BranchId int,@UserId int,@TerminalId int,@CustomerId int=NULL,@Token uniqueidentifier,
             @Lines nvarchar(max),@Payments nvarchar(max),@ConfirmedTotal decimal(28,9)
            AS
            BEGIN
             SET NOCOUNT ON; SET XACT_ABORT ON;
             IF @@TRANCOUNT<>0 THROW 51700,''Sales requires its own transaction.'',1;
             IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000''
                OR COALESCE(ISJSON(@Lines),0)<>1 OR COALESCE(ISJSON(@Payments),0)<>1
                OR @ConfirmedTotal IS NULL OR @ConfirmedTotal<=0 OR @ConfirmedTotal<>ROUND(@ConfirmedTotal,3)
                THROW 51701,''Check invoice lines, payments and total.'',1;
             SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
             BEGIN TRY
             BEGIN TRANSACTION;
             DECLARE @lock int;
             EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
             IF @lock<0 THROW 51702,''Stock is busy. Retry.'',1;
             DECLARE @inventory bit,@vat bit,@credit bit,@split bit,@customer bit;
             SELECT @inventory=Inventory,@vat=Vat,@credit=CreditSales,@split=SplitPayment,@customer=Customer
             FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1;
             IF @inventory IS NULL THROW 51703,''Sales is disabled.'',1;
             DECLARE @admin bit=0;
             IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
             OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
             OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Sales.View''),(N''Sales.Add''),(N''Sales.Post'')) p(Permission)
             WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
             THROW 51704,''User, branch or sales permission denied.'',1;
             IF NOT EXISTS(SELECT 1 FROM dbo.PosTerminals WHERE Id=@TerminalId AND BranchId=@BranchId AND Active=1)
             THROW 51704,''Select an active terminal for this branch.'',1;
             IF EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE RequestToken=@Token) THROW 51705,''Invoice already posted. Check history.'',1;
             DECLARE @name nvarchar(150),@mobile nvarchar(30);
             IF @CustomerId IS NOT NULL
             BEGIN
               SELECT @name=Name,@mobile=Mobile FROM dbo.Customers WHERE Id=@CustomerId AND Active=1 AND @customer=1;
               IF @name IS NULL THROW 51706,''Select an active customer.'',1;
             END;
             DECLARE @input TABLE(ProductId int NULL,Quantity decimal(28,9) NULL,Rate decimal(28,9) NULL,Discount decimal(28,9) NULL,TaxId int NULL);
             INSERT @input SELECT ProductId,Quantity,Rate,Discount,TaxId FROM OPENJSON(@Lines)
             WITH(ProductId int ''$.ProductId'',Quantity decimal(28,9) ''$.Quantity'',Rate decimal(28,9) ''$.Rate'',Discount decimal(28,9) ''$.Discount'',TaxId int ''$.TaxId'');
             IF (SELECT COUNT(*) FROM @input) NOT BETWEEN 1 AND 100
             OR EXISTS(SELECT 1 FROM @input WHERE ProductId IS NULL OR Quantity IS NULL OR Rate IS NULL OR Discount IS NULL
             OR Quantity<=0 OR Quantity>999999999 OR Rate<0 OR Rate>999999999 OR Discount<0 OR Discount>999999999999
             OR Quantity<>ROUND(Quantity,3) OR Rate<>ROUND(Rate,3) OR Discount<>ROUND(Discount,3))
             OR EXISTS(SELECT ProductId FROM @input GROUP BY ProductId HAVING COUNT(*)>1)
             THROW 51701,''Enter unique products and valid three-decimal amounts.'',1;
             IF EXISTS(SELECT 1 FROM @input i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND p.Active=1
             LEFT JOIN dbo.Lookups u ON u.Id=p.UnitId AND u.Active=1 AND u.Kind=5
             WHERE p.Id IS NULL OR u.Id IS NULL OR p.SellingPrice<>i.Rate)
             THROW 51707,''Product or selling price changed. Refresh the line.'',1;
             IF EXISTS(SELECT 1 FROM @input WHERE Discount>0) AND @admin=0 AND NOT EXISTS(
             SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
             WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=N''Sales.Approve'')
             THROW 51704,''Discount approval permission required.'',1;
             IF EXISTS(SELECT 1 FROM @input i LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId AND t.Kind=2 AND t.Active=1 AND t.Rate BETWEEN 0 AND 100
             WHERE i.TaxId IS NOT NULL AND (@vat=0 OR t.Id IS NULL)) THROW 51708,''Select a valid enabled tax.'',1;
             DECLARE @calculated TABLE(ProductId int PRIMARY KEY,UnitId int,ProductCode nvarchar(30),ProductName nvarchar(150),
             ArabicName nvarchar(150),UnitCode nvarchar(30),Quantity decimal(18,3),Rate decimal(18,3),Discount decimal(18,3),
             TaxId int,TaxRate decimal(7,3),NetAmount decimal(18,3),TaxAmount decimal(18,3));
             INSERT @calculated
             SELECT p.Id,p.UnitId,p.Code,p.Name,p.ArabicName,u.Code,CONVERT(decimal(18,3),i.Quantity),p.SellingPrice,
             CONVERT(decimal(18,3),i.Discount),i.TaxId,COALESCE(t.Rate,0),n.Net,
             CONVERT(decimal(18,3),ROUND(n.Net*COALESCE(t.Rate,0)/100,3))
             FROM @input i JOIN dbo.Products p ON p.Id=i.ProductId JOIN dbo.Lookups u ON u.Id=p.UnitId
             LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId
             CROSS APPLY(SELECT CONVERT(decimal(18,3),ROUND(CONVERT(decimal(18,3),i.Quantity)*p.SellingPrice,3))-CONVERT(decimal(18,3),i.Discount) AS Net) n;
             IF EXISTS(SELECT 1 FROM @calculated WHERE NetAmount<0) THROW 51701,''Discount exceeds line amount.'',1;
             DECLARE @total decimal(18,3);
             SELECT @total=SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) FROM @calculated;
             IF @total<=0 OR @ConfirmedTotal<>@total THROW 51709,''Confirmed total differs from current calculated total.'',1;
             DECLARE @tenders TABLE(PaymentTypeId int NULL,Amount decimal(28,9) NULL);
             INSERT @tenders SELECT PaymentTypeId,Amount FROM OPENJSON(@Payments) WITH(PaymentTypeId int ''$.PaymentTypeId'',Amount decimal(28,9) ''$.Amount'');
             IF (SELECT COUNT(*) FROM @tenders)>10 OR EXISTS(SELECT 1 FROM @tenders a LEFT JOIN dbo.Lookups p
             ON p.Id=a.PaymentTypeId AND p.Kind=1 AND p.Active=1 AND p.Code<>N''CREDIT''
             WHERE p.Id IS NULL OR a.Amount IS NULL OR a.Amount<=0 OR a.Amount>999999999999999.999 OR a.Amount<>ROUND(a.Amount,3))
             OR EXISTS(SELECT PaymentTypeId FROM @tenders GROUP BY PaymentTypeId HAVING COUNT(*)>1)
             OR (@split=0 AND (SELECT COUNT(*) FROM @tenders)>1)
             THROW 51710,''Invalid or disabled payment combination.'',1;
             DECLARE @paid decimal(18,3);
             SELECT @paid=COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0) FROM @tenders;
             IF @paid>@total OR (@paid<@total AND (@credit=0 OR @CustomerId IS NULL))
             THROW 51710,''Payment must equal total unless credit sales and a customer are available.'',1;
             DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10),@posted datetime2=SYSUTCDATETIME();
             SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=7;
             IF @next IS NULL OR @next>=999999999 THROW 51711,''Configure invoice numbering.'',1;
             SET @value=CONVERT(nvarchar(10),@next);
             SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
             UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=7;
             INSERT dbo.SalesInvoices(BranchId,Number,CustomerId,CustomerName,CustomerMobile,TerminalId,InventoryEnabled,RequestToken,UserId,PostedUtc)
             VALUES(@BranchId,@number,@CustomerId,@name,@mobile,@TerminalId,@inventory,@Token,@UserId,@posted);
             DECLARE @id int=CONVERT(int,SCOPE_IDENTITY()),@voucher int;
             INSERT dbo.SalesLines(InvoiceId,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount)
             SELECT @id,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount FROM @calculated;
             INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc)
             SELECT @id,t.PaymentTypeId,l.Code,t.Amount,@UserId,@posted FROM @tenders t JOIN dbo.Lookups l ON l.Id=t.PaymentTypeId;
             IF @inventory=1
             BEGIN
               DECLARE @note nvarchar(250)=N''Sales invoice ''+@number;
               EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=3,@UserId=@UserId,@Token=@Token,
                @Note=@note,@Lines=NULL,@VoucherId=@voucher OUTPUT,@SaleId=@id;
               UPDATE dbo.SalesInvoices SET StockVoucherId=@voucher WHERE Id=@id;
             END;
             COMMIT;
             SELECT @id;
             END TRY
             BEGIN CATCH
             IF XACT_STATE()<>0 ROLLBACK;
             THROW;
             END CATCH;
            END');
            """);
        migrationBuilder.Sql("""
            EXEC(N'ALTER PROCEDURE dbo.PostCustomerReceipt
             @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@PaymentTypeId int,
             @Amount decimal(28,9),@Reference nvarchar(100)=NULL,@OriginalId int=NULL
            AS
            BEGIN
             SET NOCOUNT ON; SET XACT_ABORT ON;
             IF @@TRANCOUNT<>0 THROW 51800,''Receipt requires its own transaction.'',1;
             IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000''
             OR (@OriginalId IS NULL AND (@Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)))
             OR (@OriginalId IS NOT NULL AND (@OriginalId<=0 OR NULLIF(LTRIM(RTRIM(@Reference)),N'''') IS NULL))
             THROW 51801,''Check receipt amount or correction reason.'',1;
             SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
             BEGIN TRY
             BEGIN TRANSACTION;
             DECLARE @lock int;
             EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:SalesDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
             IF @lock<0 THROW 51802,''Sales accounts are busy.'',1;
             IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1 AND Customer=1 AND Accounting=1)
             THROW 51803,''Customer accounts are disabled.'',1;
             DECLARE @admin bit=0;
             IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
             OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
             OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''CustomerAccounts.View''),(N''CustomerAccounts.Post''),(CASE WHEN @OriginalId IS NULL THEN N''CustomerAccounts.Post'' ELSE N''CustomerAccounts.Reverse'' END)) p(Permission)
             WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
             THROW 51804,''Customer account permission denied.'',1;
             IF EXISTS(SELECT 1 FROM dbo.SalesPayments WHERE RequestToken=@Token) THROW 51805,''Receipt already posted.'',1;
             DECLARE @paymentCode nvarchar(30);
             IF @OriginalId IS NOT NULL
             BEGIN
                SET @InvoiceId=NULL;
                SELECT @InvoiceId=p.InvoiceId,@PaymentTypeId=p.PaymentTypeId,@paymentCode=p.PaymentCode,@Amount=p.Amount
                FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId
                WHERE p.Id=@OriginalId AND i.BranchId=@BranchId AND p.OriginalId IS NULL AND p.ReturnId IS NULL;
                IF @InvoiceId IS NULL OR EXISTS(SELECT 1 FROM dbo.SalesPayments WHERE OriginalId=@OriginalId)
                THROW 51806,''Receipt cannot be reversed.'',1;
             END
             ELSE
             BEGIN
                SELECT @paymentCode=Code FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N''CREDIT'';
                IF @paymentCode IS NULL THROW 51801,''Select an active payment type.'',1;
             END;
             IF NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId AND CustomerId IS NOT NULL)
             OR EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE InvoiceId=@InvoiceId)
             THROW 51806,''Invoice unavailable or returned.'',1;
             DECLARE @total decimal(18,3),@paid decimal(18,3);
             SELECT @total=SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) FROM dbo.SalesLines WHERE InvoiceId=@InvoiceId;
             SELECT @paid=COALESCE(SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL AND ReturnId IS NULL THEN Amount ELSE -Amount END)),0)
             FROM dbo.SalesPayments WHERE InvoiceId=@InvoiceId;
             IF @total IS NULL OR @paid<0 OR (@OriginalId IS NULL AND @Amount>@total-@paid) OR (@OriginalId IS NOT NULL AND @Amount>@paid)
             THROW 51807,''Receipt exceeds available balance.'',1;
             DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10);
             SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=10;
             IF @next IS NULL OR @next>=999999999 THROW 51808,''Configure payment document numbering.'',1;
             SET @value=CONVERT(nvarchar(10),@next);
             SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
             IF EXISTS(SELECT 1 FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId WHERE i.BranchId=@BranchId AND p.ReceiptNumber=@number)
             OR EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE BranchId=@BranchId AND Number=@number)
             THROW 51808,''Payment number already used.'',1;
             UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=10;
             INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc,ReceiptNumber,RequestToken,Reference,OriginalId)
             VALUES(@InvoiceId,@PaymentTypeId,@paymentCode,@Amount,@UserId,SYSUTCDATETIME(),@number,@Token,NULLIF(LTRIM(RTRIM(@Reference)),N''''),@OriginalId);
             COMMIT;
             SELECT @InvoiceId;
             END TRY
             BEGIN CATCH
             IF XACT_STATE()<>0 ROLLBACK;
             THROW;
             END CATCH;
            END');
            """);
        migrationBuilder.Sql("""
            EXEC(N'ALTER PROCEDURE dbo.PostSalesReturn
             @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@Note nvarchar(250),
             @ConfirmedRefund decimal(28,9),@Confirmed bit
            AS
            BEGIN
             SET NOCOUNT ON; SET XACT_ABORT ON;
             IF @@TRANCOUNT<>0 THROW 51900,''Return requires its own transaction.'',1;
             IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR NULLIF(LTRIM(RTRIM(@Note)),N'''') IS NULL
             OR @ConfirmedRefund IS NULL OR @ConfirmedRefund<0 OR @ConfirmedRefund<>ROUND(@ConfirmedRefund,3)
             THROW 51901,''Enter return reason and confirmed refund.'',1;
             SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
             BEGIN TRY
             BEGIN TRANSACTION;
             DECLARE @lock int;
             EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
             IF @lock<0 THROW 51902,''Stock is busy.'',1;
             EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:SalesDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
             IF @lock<0 THROW 51902,''Sales accounts are busy.'',1;
             DECLARE @inventory bit;
             SELECT @inventory=Inventory FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1;
             IF @inventory IS NULL THROW 51903,''Sales disabled.'',1;
             DECLARE @admin bit=0;
             IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
             OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
             OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Sales.View''),(N''Sales.Post''),(N''Sales.Reverse'')) p(Permission)
             WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
             THROW 51904,''Sales return permission denied.'',1;
             IF EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE RequestToken=@Token OR InvoiceId=@InvoiceId)
             THROW 51905,''Invoice already returned.'',1;
             DECLARE @originalStock bit,@originalVoucher int;
             SELECT @originalStock=InventoryEnabled,@originalVoucher=StockVoucherId FROM dbo.SalesInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId;
             IF @originalStock IS NULL OR (@originalStock=1 AND (@inventory=0 OR @originalVoucher IS NULL))
             THROW 51906,''Invoice unavailable or original inventory posting requires enabled inventory.'',1;
             DECLARE @refunds TABLE(PaymentTypeId int,PaymentCode nvarchar(30),Amount decimal(18,3));
             INSERT @refunds SELECT PaymentTypeId,PaymentCode,CONVERT(decimal(18,3),SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END)))
             FROM dbo.SalesPayments WHERE InvoiceId=@InvoiceId AND ReturnId IS NULL GROUP BY PaymentTypeId,PaymentCode;
             DECLARE @refund decimal(18,3),@total decimal(18,3);
             SELECT @refund=COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0) FROM @refunds;
             SELECT @total=SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) FROM dbo.SalesLines WHERE InvoiceId=@InvoiceId;
             IF @total IS NULL OR @refund>@total OR EXISTS(SELECT 1 FROM @refunds WHERE Amount<0)
             OR @refund<>@ConfirmedRefund OR ISNULL(@Confirmed,0)<>1
             THROW 51907,''Actual refund must equal the collected amount and be confirmed.'',1;
             DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10),@posted datetime2=SYSUTCDATETIME();
             SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=8;
             IF @next IS NULL OR @next>=999999999 THROW 51908,''Configure sales return numbering.'',1;
             SET @value=CONVERT(nvarchar(10),@next);
             SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
             UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=8;
             INSERT dbo.SalesReturns(InvoiceId,BranchId,Number,RequestToken,Note,UserId,PostedUtc)
             VALUES(@InvoiceId,@BranchId,@number,@Token,LTRIM(RTRIM(@Note)),@UserId,@posted);
             DECLARE @returnId int=CONVERT(int,SCOPE_IDENTITY()),@voucher int;
             INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc,ReturnId)
             SELECT @InvoiceId,PaymentTypeId,PaymentCode,Amount,@UserId,@posted,@returnId FROM @refunds WHERE Amount>0;
             IF @originalStock=1
             BEGIN
               DECLARE @stockNote nvarchar(250)=N''Sales return ''+@number;
               EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=2,@UserId=@UserId,@Token=@Token,
                @Note=@stockNote,@Lines=NULL,@VoucherId=@voucher OUTPUT,@SalesReturnId=@returnId;
               UPDATE dbo.SalesReturns SET StockVoucherId=@voucher WHERE Id=@returnId;
             END;
             COMMIT;
             END TRY
             BEGIN CATCH
             IF XACT_STATE()<>0 ROLLBACK;
             THROW;
             END CATCH;
            END');
            """);
        migrationBuilder.Sql("""
            IF EXISTS(SELECT 1 FROM sys.sql_expression_dependencies d
             JOIN sys.objects o ON o.object_id=d.referencing_id
             WHERE d.referenced_id=OBJECT_ID(N'dbo.UserRoles') AND o.type IN(N'P',N'V',N'FN',N'IF',N'TF',N'TR'))
             THROW 52010,N'Unexpected UserRoles SQL dependency. Review before removing the table.',1;
            DROP TABLE dbo.UserRoles;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Restore the verified pre-upgrade database backup to roll back this role conversion.");
}
