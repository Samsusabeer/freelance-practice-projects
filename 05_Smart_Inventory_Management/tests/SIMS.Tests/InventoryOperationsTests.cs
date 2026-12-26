using Microsoft.Data.Sqlite;
using SIMS.Infrastructure.Data;
using SIMS.Infrastructure.Inventory;
using Xunit;

namespace SIMS.Tests;

public sealed class InventoryOperationsTests : IDisposable
{
    private readonly string _directory=Path.Combine(Path.GetTempPath(),"SIMS_InventoryOps_"+Guid.NewGuid().ToString("N"));
    private readonly SqliteConnectionFactory _factory;
    private readonly SqliteInventoryOperations _service;
    private static DateOnly Today=>DateOnly.FromDateTime(DateTime.Today);
    public InventoryOperationsTests()
    {
        _factory=new SqliteConnectionFactory(Path.Combine(_directory,"test.db"));
        new DatabaseInitializer(_factory).Initialize();
        using(var c=_factory.OpenConnection()) SqliteConnection.ClearPool(c);
        Execute("""
            INSERT INTO Categories(Id,Name) VALUES(1,'Electronics');
            INSERT INTO Products(Id,SKU,Name,CategoryId,CostPriceMinor,SellingPriceMinor,ReorderLevel)
                VALUES(1,'TEST-1','Monitor',1,10000,15000,5);
            INSERT INTO Suppliers(Id,Name) VALUES(1,'Supplier');
            """);
        _service=new SqliteInventoryOperations(_factory);
    }
    private void Execute(string sql)
    {
        using var c=new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource=_factory.DatabasePath,Mode=SqliteOpenMode.ReadWrite,ForeignKeys=true,Pooling=false}.ToString());
        c.Open(); using var cmd=c.CreateCommand(); cmd.CommandText=sql; cmd.ExecuteNonQuery();
    }
    private long Scalar(string sql)
    {
        using var c=new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource=_factory.DatabasePath,Mode=SqliteOpenMode.ReadOnly,Pooling=false}.ToString());
        c.Open(); using var cmd=c.CreateCommand(); cmd.CommandText=sql; return Convert.ToInt64(cmd.ExecuteScalar());
    }
    [Fact] public void OPS01_PurchasePostsAllThreeRecords()
    {
        var reference=_service.PostPurchase(1,1,10,10000,Today);
        Assert.StartsWith("PUR-",reference);
        Assert.Equal(10L,Assert.Single(_service.Products()).Stock);
        Assert.Equal(1L,Scalar("SELECT COUNT(*) FROM Purchases"));
        Assert.Equal(1L,Scalar("SELECT COUNT(*) FROM PurchaseItems"));
        Assert.Equal("IN",Assert.Single(_service.Movements()).Direction);
        Assert.Equal(1000m,Assert.Single(_service.Entries(true)).Total);
    }
    [Fact] public void OPS02_SaleDeductsStockAndLinksMovement()
    {
        _service.PostPurchase(1,1,10,10000,Today);
        var reference=_service.PostSale("Customer",1,4,15000,Today);
        Assert.StartsWith("SAL-",reference);
        Assert.Equal(6L,Assert.Single(_service.Products()).Stock);
        Assert.Equal(600m,Assert.Single(_service.Entries(false)).Total);
        Assert.Equal(1L,Scalar("SELECT COUNT(*) FROM StockMovements WHERE SaleItemId IS NOT NULL AND MovementType='OUT'"));
    }
    [Fact] public void OPS03_InsufficientStockDoesNotWrite()
    {
        _service.PostPurchase(1,1,2,10000,Today);
        Assert.Throws<InvalidOperationException>(()=>_service.PostSale(null,1,3,15000,Today));
        Assert.Equal(0L,Scalar("SELECT COUNT(*) FROM Sales"));
        Assert.Equal(0L,Scalar("SELECT COUNT(*) FROM SaleItems"));
        Assert.Single(_service.Movements());
        Assert.Equal(2L,Assert.Single(_service.Products()).Stock);
    }
    [Fact] public void OPS04_InvalidInputsRejected()
    {
        Assert.Throws<ArgumentException>(()=>_service.PostPurchase(1,1,0,100,Today));
        Assert.Throws<ArgumentException>(()=>_service.PostSale(null,1,1,-1,Today));
        Assert.Throws<ArgumentException>(()=>_service.PostPurchase(1,1,1,100,Today.AddDays(1)));
        Assert.Empty(_service.Movements());
    }
    [Fact] public void OPS05_InactiveSupplierRejected()
    {
        Execute("UPDATE Suppliers SET IsActive=0 WHERE Id=1");
        Assert.Empty(_service.Suppliers());
        Assert.Throws<InvalidOperationException>(()=>_service.PostPurchase(1,1,1,100,Today));
        Assert.Empty(_service.Movements());
    }
    [Fact] public void OPS06_InactiveProductRejected()
    {
        Execute("UPDATE Products SET IsActive=0 WHERE Id=1");
        Assert.Empty(_service.Products());
        Assert.Throws<InvalidOperationException>(()=>_service.PostPurchase(1,1,1,100,Today));
        Assert.Empty(_service.Movements());
    }
    [Fact] public void OPS07_LowStockReportAndTotals()
    {
        _service.PostPurchase(1,1,10,10000,Today);
        Assert.Empty(_service.Report(true));
        _service.PostSale(null,1,5,15000,Today);
        var row=Assert.Single(_service.Report(true));
        Assert.Equal(5L,row.Stock); Assert.Equal(500m,row.StockValue);
        Assert.Equal(1000m,row.Purchases); Assert.Equal(750m,row.Sales);
    }
    [Fact] public void OPS08_FailureAfterHeaderRollsBack()
    {
        Execute("""
            CREATE TRIGGER fail_movement BEFORE INSERT ON StockMovements
            BEGIN SELECT RAISE(ABORT,'forced rollback'); END;
            """);
        Assert.Throws<SqliteException>(()=>_service.PostPurchase(1,1,1,100,Today));
        Assert.Equal(0L,Scalar("SELECT COUNT(*) FROM Purchases"));
        Assert.Equal(0L,Scalar("SELECT COUNT(*) FROM PurchaseItems"));
        Assert.Empty(_service.Movements());
    }
    [Fact] public void OPS09_BackupIsReadableAndCannotOverwrite()
    {
        _service.PostPurchase(1,1,3,10000,Today);
        string target=Path.Combine(_directory,"backup.db"); _service.Backup(target);
        var copy=new SqliteInventoryOperations(new SqliteConnectionFactory(target));
        Assert.Equal(3L,Assert.Single(copy.Products()).Stock);
        Assert.Throws<IOException>(()=>_service.Backup(target));
    }
    [Fact] public void OPS10_FullStockSaleAllowsZeroButNotNegative()
    {
        _service.PostPurchase(1,1,2,100,Today);
        _service.PostSale(null,1,2,200,Today);
        Assert.Equal(0L,Assert.Single(_service.Products()).Stock);
        Assert.Throws<InvalidOperationException>(()=>_service.PostSale(null,1,1,200,Today));
        Assert.Equal(1L,Scalar("SELECT COUNT(*) FROM Sales"));
        Assert.Equal(2L,Scalar("SELECT COUNT(*) FROM AuditLogs"));
    }
    public void Dispose() { Directory.Delete(_directory,true); }
}
