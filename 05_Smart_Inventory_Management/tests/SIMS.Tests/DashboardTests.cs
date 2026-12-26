using Microsoft.Data.Sqlite;
using SIMS.Application.Dashboard;
using SIMS.Infrastructure.Data;
using SIMS.Infrastructure.Dashboard;
using System.Security.Cryptography;
using Xunit;

namespace SIMS.Tests;

public sealed class DashboardTests : IDisposable
{
    private readonly string _folder;
    private readonly SqliteConnectionFactory _factory;
    private readonly SqliteDashboardService _service;

    public DashboardTests()
    {
        _folder = Path.Combine(
            Path.GetTempPath(),
            "SIMS_DashboardTests",
            Guid.NewGuid().ToString("N"));

        _factory = new SqliteConnectionFactory(
            Path.Combine(_folder, "dashboard_test.db"));

        new DatabaseInitializer(_factory).Initialize();

        _service = new SqliteDashboardService(_factory);
    }

    private void Execute(string sql)
    {
        using var connection = _factory.OpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private void SeedInventory()
    {
        Execute("""
            INSERT INTO Categories (Id, Name)
            VALUES (1, 'Electronics');

            INSERT INTO Products
                (Id, SKU, Name, CategoryId, ReorderLevel)
            VALUES
                (1, 'LAP-001', 'Laptop', 1, 10),
                (2, 'MOU-001', 'Mouse', 1, 10),
                (3, 'KEY-001', 'Keyboard', 1, 5),
                (4, 'MON-001', 'Monitor', 1, 10);

            INSERT INTO Suppliers (Id, Name)
            VALUES
                (1, 'Supplier A'),
                (2, 'Supplier B'),
                (3, 'Supplier C');

            INSERT INTO StockMovements
                (ProductId, MovementType, Quantity)
            VALUES
                (1, 'IN', 50),
                (1, 'OUT', 15),
                (2, 'IN', 30),
                (2, 'OUT', 25),
                (3, 'IN', 20),
                (3, 'OUT', 20),
                (4, 'IN', 40),
                (4, 'OUT', 10);
            """);
    }

    [Fact]
    public void DASH01_EmptyDatabaseReturnsZero()
    {
        Assert.Equal(
            new DashboardSummary(0, 0, 0, 0),
            _service.GetSummary());
    }

    [Fact]
    public void DASH02_ActiveProductCountIsCorrect()
    {
        SeedInventory();

        Assert.Equal(
            4L, _service.GetSummary().TotalProducts);
    }

    [Fact]
    public void DASH03_StockBalanceIsCorrect()
    {
        SeedInventory();

        Assert.Equal(
            70L, _service.GetSummary().StockUnits);
    }

    [Fact]
    public void DASH04_LowStockCountIsCorrect()
    {
        SeedInventory();

        Assert.Equal(
            2L, _service.GetSummary().LowStockProducts);
    }

    [Fact]
    public void DASH05_ReorderBoundaryIsIncluded()
    {
        SeedInventory();

        Execute("""
            INSERT INTO StockMovements
                (ProductId, MovementType, Quantity)
            VALUES (1, 'OUT', 25);
            """);

        var summary = _service.GetSummary();

        Assert.Equal(45L, summary.StockUnits);
        Assert.Equal(3L, summary.LowStockProducts);
    }

    [Fact]
    public void DASH06_InactiveProductsAreExcluded()
    {
        SeedInventory();

        Execute("""
            UPDATE Products
            SET IsActive = 0
            WHERE Id IN (1, 2);
            """);

        var summary = _service.GetSummary();

        Assert.Equal(2L, summary.TotalProducts);
        Assert.Equal(30L, summary.StockUnits);
        Assert.Equal(1L, summary.LowStockProducts);
    }

    [Fact]
    public void DASH07_OnlyActiveSuppliersAreCounted()
    {
        SeedInventory();

        Execute("""
            UPDATE Suppliers
            SET IsActive = 0
            WHERE Id = 3;
            """);

        Assert.Equal(
            2L, _service.GetSummary().TotalSuppliers);
    }

    [Fact]
    public void DASH08_ProductWithoutMovementsHasZeroStock()
    {
        SeedInventory();

        Execute("""
            INSERT INTO Products
                (SKU, Name, CategoryId, ReorderLevel)
            VALUES
                ('NEW-001', 'New Product', 1, 5);
            """);

        var summary = _service.GetSummary();

        Assert.Equal(5L, summary.TotalProducts);
        Assert.Equal(70L, summary.StockUnits);
        Assert.Equal(3L, summary.LowStockProducts);
    }

    [Fact]
    public void DASH09_RepeatedSummaryIsConsistent()
    {
        SeedInventory();

        var first = _service.GetSummary();

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(first, _service.GetSummary());
        }
    }

    [Fact]
    public void DASH10_CompleteDashboardIsCorrect()
    {
        SeedInventory();

        Assert.Equal(
            new DashboardSummary(4, 70, 2, 3),
            _service.GetSummary());
    }

    [Fact]
    public void DASH11_SummaryDoesNotModifyDatabase()
    {
        SeedInventory();

        SqliteConnection.ClearAllPools();

        var before = SHA256.HashData(
            File.ReadAllBytes(_factory.DatabasePath));

        _service.GetSummary();
        _service.GetSummary();

        SqliteConnection.ClearAllPools();

        var after = SHA256.HashData(
            File.ReadAllBytes(_factory.DatabasePath));

        Assert.Equal(
            Convert.ToHexString(before),
            Convert.ToHexString(after));
    }

    [Fact]
    public void DASH12_MissingDatabaseIsRejected()
    {
        var missingPath = Path.Combine(
            _folder, "missing.db");

        var factory = new SqliteConnectionFactory(
            missingPath);

        var service = new SqliteDashboardService(factory);

        Assert.Throws<SqliteException>(
            () => service.GetSummary());

        Assert.False(File.Exists(missingPath));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }
}
