using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261220121000_CounterPosWorkflow")]
public sealed class CounterPosWorkflow : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE dbo.SalesLines ADD BatterySerial nvarchar(80) NULL, InstallationDate date NULL, WarrantyMonths smallint NULL,
                ExchangeCredit decimal(18,3) NOT NULL CONSTRAINT DF_SalesLines_ExchangeCredit DEFAULT(0);
            """);
        migrationBuilder.Sql("""
            ALTER TABLE dbo.SalesLines ADD CONSTRAINT CK_SalesLines_CounterBattery
                CHECK ((WarrantyMonths IS NULL OR WarrantyMonths BETWEEN 1 AND 1200) AND ExchangeCredit>=0 AND ExchangeCredit<=Discount);
            CREATE TABLE dbo.SalesDrafts (
                Id int IDENTITY PRIMARY KEY,
                BranchId int NOT NULL REFERENCES dbo.Branches(Id),
                UserId int NOT NULL REFERENCES dbo.Users(UserId),
                RequestToken uniqueidentifier NOT NULL UNIQUE,
                Payload nvarchar(max) NOT NULL,
                UpdatedUtc datetime2 NOT NULL,
                RowVersion rowversion NOT NULL,
                CONSTRAINT CK_SalesDrafts_Payload CHECK(ISJSON(Payload)=1 AND DATALENGTH(Payload)<=262144));
            CREATE INDEX IX_SalesDrafts_BranchUser ON dbo.SalesDrafts(BranchId,UserId,UpdatedUtc);
            """);
        migrationBuilder.Sql("""
            CREATE OR ALTER PROCEDURE dbo.SaveCounterPosDraft
                @BranchId int,@UserId int,@Token uniqueidentifier,@Payload nvarchar(max),
                @Id int=NULL,@Version binary(8)=NULL
            AS
            BEGIN
                SET NOCOUNT ON;
                SET XACT_ABORT ON;
                BEGIN TRANSACTION;
                IF EXISTS(SELECT 1 FROM dbo.SalesInvoices WITH(UPDLOCK,HOLDLOCK) WHERE RequestToken=@Token)
                   THROW 51712,'Invoice already posted. Draft cannot be changed.',1;
                IF @Id IS NULL
                BEGIN
                    INSERT dbo.SalesDrafts(BranchId,UserId,RequestToken,Payload,UpdatedUtc)
                        VALUES(@BranchId,@UserId,@Token,@Payload,SYSUTCDATETIME());
                    SET @Id=CONVERT(int,SCOPE_IDENTITY());
                END
                ELSE
                BEGIN
                    UPDATE dbo.SalesDrafts SET Payload=@Payload,UpdatedUtc=SYSUTCDATETIME()
                    WHERE Id=@Id AND BranchId=@BranchId AND UserId=@UserId AND RequestToken=@Token AND RowVersion=@Version;
                    IF @@ROWCOUNT<>1 THROW 51712,'Draft changed. Reopen it.',1;
                END;
                COMMIT;
                SELECT @Id;
            END;
            """);
        Patch(migrationBuilder, "PostSalesInvoice",
            ("@CorrectionRefunds nvarchar(max)=NULL",
             "@CorrectionRefunds nvarchar(max)=NULL,@Counter bit=0,@DraftId int=NULL,@DraftVersion binary(8)=NULL,@ExchangeProductId int=NULL,@ExchangeBrandId int=NULL,@ExchangeModel nvarchar(80)=NULL,@ExchangeCredit decimal(28,9)=NULL"),
            ("IF EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE RequestToken=@Token) THROW 51705,'Invoice already posted. Check history.',1;",
             """
             IF EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE RequestToken=@Token) THROW 51705,'Invoice already posted. Check history.',1;
             IF ((@DraftId IS NOT NULL OR @DraftVersion IS NOT NULL) AND
                (ISNULL(@Counter,0)<>1 OR @JobId IS NOT NULL OR @QuotationId IS NOT NULL OR @CorrectsInvoiceId IS NOT NULL OR NOT EXISTS(
                 SELECT 1 FROM dbo.SalesDrafts WITH(UPDLOCK,HOLDLOCK) WHERE Id=@DraftId AND BranchId=@BranchId AND UserId=@UserId AND RequestToken=@Token AND RowVersion=@DraftVersion)))
                OR (@DraftId IS NULL AND EXISTS(SELECT 1 FROM dbo.SalesDrafts WITH(HOLDLOCK) WHERE RequestToken=@Token))
                 THROW 51712,'Draft changed or is not available. Reopen the draft.',1;
             """),
            ("DECLARE @input TABLE(ProductId int NULL,Quantity decimal(28,9) NULL,Rate decimal(28,9) NULL,Discount decimal(28,9) NULL,TaxId int NULL);",
             "DECLARE @input TABLE(ProductId int NULL,Quantity decimal(28,9) NULL,Rate decimal(28,9) NULL,Discount decimal(28,9) NULL,TaxId int NULL,MasterRate decimal(28,9) NULL,BatterySerial nvarchar(4000) NULL,InstallationDate date NULL,WarrantyMonths int NULL);"),
            ("INSERT @input SELECT ProductId,Quantity,Rate,Discount,TaxId FROM OPENJSON(@Lines)",
             "INSERT @input SELECT ProductId,Quantity,Rate,Discount,TaxId,MasterRate,NULLIF(LTRIM(RTRIM(BatterySerial)),N''),InstallationDate,WarrantyMonths FROM OPENJSON(@Lines)"),
            ("Rate decimal(28,9) '$.Rate',Discount decimal(28,9) '$.Discount',TaxId int '$.TaxId');",
             "Rate decimal(28,9) '$.Rate',Discount decimal(28,9) '$.Discount',TaxId int '$.TaxId',MasterRate decimal(28,9) '$.MasterRate',BatterySerial nvarchar(4000) '$.BatterySerial',InstallationDate date '$.InstallationDate',WarrantyMonths int '$.WarrantyMonths');"),
            ("WHERE p.Id IS NULL OR u.Id IS NULL OR p.SellingPrice<>i.Rate)",
             "WHERE p.Id IS NULL OR u.Id IS NULL OR CASE WHEN ISNULL(@Counter,0)=1 AND @CorrectsInvoiceId IS NULL THEN CASE WHEN p.SellingPrice<=0 OR i.MasterRate IS NULL OR i.MasterRate<>p.SellingPrice OR i.Rate<p.SellingPrice THEN 1 ELSE 0 END ELSE CASE WHEN p.SellingPrice<>i.Rate THEN 1 ELSE 0 END END=1)"),
            ("IF EXISTS(SELECT 1 FROM @input WHERE Discount>0) AND @admin=0 AND NOT EXISTS(",
             """
             IF EXISTS(SELECT 1 FROM @input i JOIN dbo.Products p ON p.Id=i.ProductId JOIN dbo.Lookups u ON u.Id=p.UnitId
                 WHERE (i.BatterySerial IS NOT NULL OR i.InstallationDate IS NOT NULL OR i.WarrantyMonths IS NOT NULL)
                 AND (ISNULL(@Counter,0)<>1 OR @CorrectsInvoiceId IS NOT NULL OR p.BatteryCoreEligible<>1 OR u.Code<>N'PCS'
                   OR LEN(i.BatterySerial)>80 OR (i.BatterySerial IS NOT NULL AND i.Quantity<>1)
                   OR i.WarrantyMonths NOT BETWEEN 1 AND 1200))
                 THROW 51712,'Check the battery line, serial number and warranty before posting.',1;
             IF @ExchangeProductId IS NOT NULL OR @ExchangeBrandId IS NOT NULL OR @ExchangeModel IS NOT NULL OR @ExchangeCredit IS NOT NULL
             BEGIN
                 IF ISNULL(@Counter,0)<>1 OR @CorrectsInvoiceId IS NOT NULL OR @ExchangeProductId IS NULL OR @ExchangeBrandId IS NULL
                    OR @ExchangeCredit IS NULL OR @ExchangeCredit<0 OR @ExchangeCredit>999999999.999 OR @ExchangeCredit<>ROUND(@ExchangeCredit,3)
                    OR NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@ExchangeBrandId AND Kind=7 AND Active=1)
                    OR NOT EXISTS(SELECT 1 FROM @input i JOIN dbo.Products p ON p.Id=i.ProductId JOIN dbo.Lookups u ON u.Id=p.UnitId
                         WHERE i.ProductId=@ExchangeProductId AND p.BatteryCoreEligible=1 AND u.Code=N'PCS'
                           AND i.Quantity>=1 AND @ExchangeCredit<=ROUND(i.Quantity*i.Rate,3)-i.Discount)
                     THROW 51712,'Check old battery brand, eligible line, and exchange credit.',1;
                 UPDATE @input SET Discount=Discount+@ExchangeCredit WHERE ProductId=@ExchangeProductId;
             END;
             IF EXISTS(SELECT 1 FROM @input WHERE Discount>0) AND @admin=0 AND NOT EXISTS(
             """),
            ("CONVERT(decimal(18,3),i.Quantity),p.SellingPrice,", "CONVERT(decimal(18,3),i.Quantity),CONVERT(decimal(18,3),i.Rate),"),
            ("ROUND(CONVERT(decimal(18,3),i.Quantity)*p.SellingPrice,3)", "ROUND(CONVERT(decimal(18,3),i.Quantity)*CONVERT(decimal(18,3),i.Rate),3)"),
            ("IF @customer=1 AND (@requireCustomer=1 OR @requireMobile=1) AND",
             "IF @customer=1 AND (ISNULL(@Counter,0)=0 OR @CustomerId IS NOT NULL) AND (@requireCustomer=1 OR @requireMobile=1) AND"),
            ("IF @customer=1 AND @requireMobile=1 AND",
             "IF @customer=1 AND (ISNULL(@Counter,0)=0 OR @CustomerId IS NOT NULL) AND @requireMobile=1 AND"),
            (" INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc,CashReceived,ChangeAmount)",
             """
              IF ISNULL(@Counter,0)=1 AND @JobId IS NULL AND @QuotationId IS NULL AND @CorrectsInvoiceId IS NULL
              BEGIN
                 UPDATE l SET BatterySerial=i.BatterySerial,InstallationDate=i.InstallationDate,WarrantyMonths=i.WarrantyMonths,
                       ExchangeCredit=CASE WHEN l.ProductId=@ExchangeProductId THEN COALESCE(@ExchangeCredit,0) ELSE 0 END
                 FROM dbo.SalesLines l JOIN @input i ON i.ProductId=l.ProductId WHERE l.InvoiceId=@id;
                 IF @ExchangeProductId IS NOT NULL
                 BEGIN
                     DECLARE @coreLineId int,@coreIdentity nvarchar(150),@coreLocation nvarchar(250),@coreId int;
                     SELECT @coreLineId=Id FROM dbo.SalesLines WHERE InvoiceId=@id AND ProductId=@ExchangeProductId;
                     SELECT @coreIdentity=LEFT(Name+COALESCE(N' / '+NULLIF(LTRIM(RTRIM(@ExchangeModel)),N''),N''),150)
                         FROM dbo.Lookups WHERE Id=@ExchangeBrandId;
                     SELECT @coreLocation=Name FROM dbo.PosTerminals WHERE Id=@TerminalId AND BranchId=@BranchId;
                     IF @coreLineId IS NULL OR @coreIdentity IS NULL OR @coreLocation IS NULL
                         THROW 51712,'Old battery receipt cannot be recorded.',1;
                     INSERT dbo.BatteryCores(BranchId,RetailLineId,[Identity],Quantity,Location,Status,RequestToken,ReceivedBy)
                         VALUES(@BranchId,@coreLineId,@coreIdentity,1,@coreLocation,1,@Token,@UserId);
                     SET @coreId=CONVERT(int,SCOPE_IDENTITY());
                     INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
                         VALUES(@UserId,@coreId,N'BatteryCore',N'Old battery exchanged',
                            (SELECT @id InvoiceId,@coreLineId LineId,@ExchangeBrandId BrandId,@ExchangeModel Model,@ExchangeCredit Credit FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),@posted);
                 END;
              END;
              INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc,CashReceived,ChangeAmount)
             """));
        Patch(migrationBuilder, "PostSalesReturn",
            (" SET @refund=CASE WHEN @paid>@netBefore-@returnAmount",
             """
              IF EXISTS(SELECT 1 FROM dbo.BatteryCores c JOIN dbo.SalesLines l ON l.Id=c.RetailLineId
                        WHERE l.InvoiceId=@InvoiceId AND c.RequestToken=(SELECT RequestToken FROM dbo.SalesInvoices WHERE Id=@InvoiceId))
                 THROW 51910,'An exchange invoice requires a separate old-battery return workflow.',1;
              SET @refund=CASE WHEN @paid>@netBefore-@returnAmount
             """));
    }

    private static void Patch(MigrationBuilder migrationBuilder,string procedure,params (string Old,string New)[] replacements)
    {
        static string SqlString(string value) => "N'" + value.Replace("\r\n","\n").Replace("'","''") + "'";
        var substitutions=string.Join(",\n",replacements.Select((pair,index)=>$"({index+1},{SqlString(pair.Old)},{SqlString(pair.New)})"));
        migrationBuilder.Sql($"""
            DECLARE @d nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.{procedure}',N'P'));
            IF @d IS NULL THROW 51906,'Missing invoice procedure.',1;
            SET @d=REPLACE(@d,NCHAR(13)+NCHAR(10),NCHAR(10));
            WHILE LEFT(@d,1) IN(N' ',NCHAR(9),NCHAR(10),NCHAR(13)) SET @d=STUFF(@d,1,1,N'');
            IF UPPER(LEFT(@d,15))=N'CREATE OR ALTER' SET @d=STUFF(@d,1,15,N'ALTER');
            ELSE IF UPPER(LEFT(@d,7))=N'CREATE ' SET @d=STUFF(@d,1,6,N'ALTER');
            IF CHARINDEX(N'ALTER PROCEDURE dbo.{procedure}',@d)<>1 THROW 51906,'Unexpected procedure header.',1;
            DECLARE @patch TABLE(Id int PRIMARY KEY,Old nvarchar(max),New nvarchar(max));
            INSERT @patch VALUES {substitutions};
            DECLARE @i int=1,@old nvarchar(max),@new nvarchar(max);
            WHILE @i<={replacements.Length}
            BEGIN
                SELECT @old=Old,@new=New FROM @patch WHERE Id=@i;
                IF DATALENGTH(@d)-DATALENGTH(REPLACE(@d COLLATE Latin1_General_100_BIN2,@old,N''))<>DATALENGTH(@old)
                    THROW 51906,'Unexpected Counter POS anchor. Stop upgrade.',1;
                SET @d=REPLACE(@d COLLATE Latin1_General_100_BIN2,@old,@new);
                SET @i+=1;
            END;
            EXEC sys.sp_executesql @d;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Preserve posted battery exchanges, serials and draft history.");
}
