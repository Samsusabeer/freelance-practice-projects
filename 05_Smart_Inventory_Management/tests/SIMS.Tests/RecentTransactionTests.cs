using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using SIMS.Application.Dashboard;
using SIMS.Infrastructure.Data;
using SIMS.Infrastructure.Dashboard;
using Xunit;

namespace SIMS.Tests;

public sealed class RecentTransactionTests : IDisposable
{
    private readonly string _folder;
    private readonly SqliteConnectionFactory _factory;
    private readonly IRecentTransactionService _service;

    public RecentTransactionTests()
    {
        _folder = Path.Combine(
            Path.GetTempPath(),
            "SIMS_RecentTransactionTests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_folder);

        _factory = new SqliteConnectionFactory(
            Path.Combine(_folder, "transaction_test.db"));

        new DatabaseInitializer(_factory).Initialize();

        _service =
            new SqliteRecentTransactionService(_factory);

        Execute("""
            INSERT INTO Categories (Id, Name)
            VALUES (1, 'Electronics');

            INSERT INTO Products
                (Id, SKU, Name, CategoryId)
            VALUES
                (1, 'TEST-001', 'Laptop', 1),
                (2, 'TEST-002', 'Mouse', 1);

            INSERT INTO Suppliers (Id, Name)
            VALUES (1, 'Test Supplier');
            """);
    }

    private void Execute(string sql)
    {
        using var connection =
            _factory.OpenConnection();

        using var command =
            connection.CreateCommand();

        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private void AddPurchase(
        long id,
        string date,
        int quantity,
        string createdAt = "2026-12-26 08:00:00")
    {
        using var connection =
            _factory.OpenConnection();

        using var transaction =
            connection.BeginTransaction();

        using var command =
            connection.CreateCommand();

        command.Transaction = transaction;

        command.CommandText = """
            INSERT INTO Purchases
                (Id, ReferenceNo, SupplierId,
                 PurchaseDate, CreatedAt)
            VALUES
                ($id, $reference, 1,
                 $date, $createdAt);

            INSERT INTO PurchaseItems
                (PurchaseId, ProductId,
                 Quantity, UnitCostMinor)
            VALUES
                ($id, 1, $quantity, 10000);
            """;

        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue(
            "$reference", $"PUR-{id:D4}");
        command.Parameters.AddWithValue("$date", date);
        command.Parameters.AddWithValue(
            "$quantity", quantity);
        command.Parameters.AddWithValue(
            "$createdAt", createdAt);

        command.ExecuteNonQuery();

        transaction.Commit();
    }

    private void AddSale(
        long id,
        string date,
        int quantity,
        string createdAt = "2026-12-26 08:00:00")
    {
        using var connection =
            _factory.OpenConnection();

        using var transaction =
            connection.BeginTransaction();

        using var command =
            connection.CreateCommand();

        command.Transaction = transaction;

        command.CommandText = """
            INSERT INTO Sales
                (Id, ReferenceNo, CustomerName,
                 SaleDate, CreatedAt)
            VALUES
                ($id, $reference, 'Test Customer',
                 $date, $createdAt);

            INSERT INTO SaleItems
                (SaleId, ProductId,
                 Quantity, UnitPriceMinor)
            VALUES
                ($id, 1, $quantity, 15000);
            """;

        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue(
            "$reference", $"SAL-{id:D4}");
        command.Parameters.AddWithValue("$date", date);
        command.Parameters.AddWithValue(
            "$quantity", quantity);
        command.Parameters.AddWithValue(
            "$createdAt", createdAt);

        command.ExecuteNonQuery();

        transaction.Commit();
    }

    private void SeedTransactions()
    {
        AddPurchase(1, "2026-12-21", 100);
        AddSale(1, "2026-12-22", 20);
        AddPurchase(2, "2026-12-23", 80);
        AddSale(2, "2026-12-24", 15);
        AddPurchase(3, "2026-12-25", 120);
        AddSale(3, "2026-12-26", 25);
    }

    [Fact]
    public void TX01_EmptyDatabaseReturnsEmptyList()
    {
        Assert.Empty(
            _service.GetRecentTransactions());
    }

    [Fact]
    public void TX02_PurchaseTransactionIsReturned()
    {
        AddPurchase(1, "2026-12-26", 100);

        var item = Assert.Single(
            _service.GetRecentTransactions());

        Assert.Equal(1L, item.TransactionId);
        Assert.Equal("PUR-0001", item.ReferenceNo);
        Assert.Equal("Purchase", item.TransactionType);
        Assert.Equal(
            new DateOnly(2026, 12, 26),
            item.TransactionDate);
        Assert.Equal(100L, item.Quantity);
    }

    [Fact]
    public void TX03_SaleTransactionIsReturned()
    {
        AddSale(1, "2026-12-26", 25);

        var item = Assert.Single(
            _service.GetRecentTransactions());

        Assert.Equal(1L, item.TransactionId);
        Assert.Equal("SAL-0001", item.ReferenceNo);
        Assert.Equal("Sale", item.TransactionType);
        Assert.Equal(
            new DateOnly(2026, 12, 26),
            item.TransactionDate);
        Assert.Equal(25L, item.Quantity);
    }

    [Fact]
    public void TX04_PurchaseQuantitiesAreAggregated()
    {
        AddPurchase(1, "2026-12-26", 100);

        Execute("""
            INSERT INTO PurchaseItems
                (PurchaseId, ProductId,
                 Quantity, UnitCostMinor)
            VALUES
                (1, 2, 50, 2000);
            """);

        var item = Assert.Single(
            _service.GetRecentTransactions());

        Assert.Equal(150L, item.Quantity);
    }

    [Fact]
    public void TX05_SaleQuantitiesAreAggregated()
    {
        AddSale(1, "2026-12-26", 25);

        Execute("""
            INSERT INTO SaleItems
                (SaleId, ProductId,
                 Quantity, UnitPriceMinor)
            VALUES
                (1, 2, 15, 3000);
            """);

        var item = Assert.Single(
            _service.GetRecentTransactions());

        Assert.Equal(40L, item.Quantity);
    }

    [Fact]
    public void TX06_PurchasesAndSalesAreCombined()
    {
        SeedTransactions();

        var result =
            _service.GetRecentTransactions(100);

        Assert.Equal(6, result.Count);

        Assert.Equal(3,
            result.Count(x =>
                x.TransactionType == "Purchase"));

        Assert.Equal(3,
            result.Count(x =>
                x.TransactionType == "Sale"));
    }

    [Fact]
    public void TX07_NewestBusinessDateAppearsFirst()
    {
        AddPurchase(
            1, "2026-12-20", 100,
            "2026-12-26 12:00:00");

        AddSale(
            1, "2026-12-26", 20,
            "2026-12-26 08:00:00");

        var result =
            _service.GetRecentTransactions();

        Assert.Equal(
            "SAL-0001", result[0].ReferenceNo);

        Assert.Equal(
            "PUR-0001", result[1].ReferenceNo);
    }

    [Fact]
    public void TX08_SameDateUsesCreatedTimestamp()
    {
        AddPurchase(
            1, "2026-12-26", 100,
            "2026-12-26 08:00:00");

        AddSale(
            1, "2026-12-26", 20,
            "2026-12-26 10:00:00");

        var result =
            _service.GetRecentTransactions();

        Assert.Equal(
            "SAL-0001", result[0].ReferenceNo);

        Assert.Equal(
            "PUR-0001", result[1].ReferenceNo);
    }

    [Fact]
    public void TX09_DefaultLimitReturnsLatestFive()
    {
        SeedTransactions();

        var result =
            _service.GetRecentTransactions();

        Assert.Equal(5, result.Count);

        Assert.Equal(
            new[]
            {
                "SAL-0003",
                "PUR-0003",
                "SAL-0002",
                "PUR-0002",
                "SAL-0001"
            },
            result.Select(x => x.ReferenceNo).ToArray());
    }

    [Fact]
    public void TX10_CustomLimitIsRespected()
    {
        SeedTransactions();

        var result =
            _service.GetRecentTransactions(2);

        Assert.Equal(2, result.Count);

        Assert.Equal(
            "SAL-0003", result[0].ReferenceNo);

        Assert.Equal(
            "PUR-0003", result[1].ReferenceNo);

        Assert.Single(
            _service.GetRecentTransactions(1));

        Assert.Equal(
            6,
            _service.GetRecentTransactions(100).Count);
    }

    [Fact]
    public void TX11_InvalidLimitsAreRejected()
    {
        foreach (var limit in new[] { -1, 0, 101 })
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => _service.GetRecentTransactions(limit));
        }
    }

    [Fact]
    public void TX12_HeadersWithoutItemsAreExcluded()
    {
        Execute("""
            INSERT INTO Purchases
                (Id, ReferenceNo, SupplierId, PurchaseDate)
            VALUES
                (1, 'EMPTY-PUR', 1, '2026-12-26');

            INSERT INTO Sales
                (Id, ReferenceNo, SaleDate)
            VALUES
                (1, 'EMPTY-SAL', '2026-12-26');
            """);

        Assert.Empty(
            _service.GetRecentTransactions());

        AddPurchase(2, "2026-12-26", 50);

        var item = Assert.Single(
            _service.GetRecentTransactions());

        Assert.Equal("PUR-0002", item.ReferenceNo);
    }

    [Fact]
    public void TX13_SortingIsDeterministic()
    {
        AddPurchase(1, "2026-12-26", 100);
        AddPurchase(2, "2026-12-26", 80);
        AddSale(1, "2026-12-26", 20);
        AddSale(2, "2026-12-26", 15);

        var expected = new[]
        {
            "PUR-0002",
            "PUR-0001",
            "SAL-0002",
            "SAL-0001"
        };

        var first =
            _service.GetRecentTransactions();

        var second =
            _service.GetRecentTransactions();

        Assert.Equal(
            expected,
            first.Select(x => x.ReferenceNo).ToArray());

        Assert.Equal(
            expected,
            second.Select(x => x.ReferenceNo).ToArray());
    }

    [Fact]
    public void TX14_SameIdsAcrossTypesArePreserved()
    {
        AddPurchase(1, "2026-12-26", 100);
        AddSale(1, "2026-12-26", 20);

        var result =
            _service.GetRecentTransactions();

        Assert.Equal(2, result.Count);

        Assert.All(
            result,
            x => Assert.Equal(1L, x.TransactionId));

        Assert.Equal(
            2,
            result.Select(x => x.TransactionType)
                .Distinct().Count());
    }

    [Fact]
    public void TX15_ReadOnlyQueryPreservesDatabase()
    {
        SeedTransactions();

        ReleaseDatabasePools();

        var before = SHA256.HashData(
            File.ReadAllBytes(_factory.DatabasePath));

        _service.GetRecentTransactions();
        _service.GetRecentTransactions(100);

        ReleaseDatabasePools();

        var after = SHA256.HashData(
            File.ReadAllBytes(_factory.DatabasePath));

        Assert.Equal(
            Convert.ToHexString(before),
            Convert.ToHexString(after));
    }

    [Fact]
    public void TX16_MissingDatabaseIsRejected()
    {
        var missingPath = Path.Combine(
            _folder, "missing.db");

        var missingFactory =
            new SqliteConnectionFactory(missingPath);

        var missingService =
            new SqliteRecentTransactionService(
                missingFactory);

        Assert.Throws<SqliteException>(
            () => missingService.GetRecentTransactions());

        Assert.False(File.Exists(missingPath));
    }

    private void ReleaseDatabasePools()
    {
        using (var connection =
            _factory.OpenConnection())
        {
            SqliteConnection.ClearPool(connection);
        }

        var builder =
            new SqliteConnectionStringBuilder
            {
                DataSource = _factory.DatabasePath,
                Mode = SqliteOpenMode.ReadOnly,
                ForeignKeys = true,
                DefaultTimeout = 30
            };

        using (var connection =
            new SqliteConnection(builder.ToString()))
        {
            SqliteConnection.ClearPool(connection);
        }
    }

    public void Dispose()
    {
        ReleaseDatabasePools();

        if (Directory.Exists(_folder))
        {
            Directory.Delete(
                _folder, recursive: true);
        }
    }
}
