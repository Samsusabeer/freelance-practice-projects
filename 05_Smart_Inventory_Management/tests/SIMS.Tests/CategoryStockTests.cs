using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using SIMS.Infrastructure.Data;
using SIMS.Infrastructure.Dashboard;
using Xunit;

namespace SIMS.Tests;

public sealed class CategoryStockTests : IDisposable
{
    private readonly string _folder;
    private readonly SqliteConnectionFactory _factory;
    private readonly SqliteCategoryStockService _service;

    public CategoryStockTests()
    {
        _folder = Path.Combine(
            Path.GetTempPath(),
            "SIMS_CategoryStockTests",
            Guid.NewGuid().ToString("N"));

        _factory = new SqliteConnectionFactory(
            Path.Combine(_folder, "category_test.db"));

        new DatabaseInitializer(_factory).Initialize();

        _service =
            new SqliteCategoryStockService(_factory);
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
            VALUES
                (1, 'Electronics'),
                (2, 'Accessories'),
                (3, 'Office Supplies'),
                (4, 'Furniture'),
                (5, 'Others');

            INSERT INTO Products
                (Id, SKU, Name, CategoryId)
            VALUES
                (1, 'CAT-001', 'Laptop', 1),
                (2, 'CAT-002', 'Monitor', 1),
                (3, 'CAT-003', 'Mouse', 2),
                (4, 'CAT-004', 'Notebook', 3),
                (5, 'CAT-005', 'Chair', 4),
                (6, 'CAT-006', 'Storage Box', 5);

            INSERT INTO StockMovements
                (ProductId, MovementType, Quantity)
            VALUES
                (1, 'IN', 300),
                (1, 'OUT', 60),
                (2, 'IN', 200),
                (2, 'OUT', 40),
                (3, 'IN', 300),
                (3, 'OUT', 50),
                (4, 'IN', 250),
                (4, 'OUT', 50),
                (5, 'IN', 150),
                (5, 'OUT', 50),
                (6, 'IN', 70),
                (6, 'OUT', 20);
            """);
    }

    [Fact]
    public void CAT01_EmptyDatabaseReturnsEmptyList()
    {
        Assert.Empty(_service.GetCategoryStock());
    }

    [Fact]
    public void CAT02_CategoryCountIsCorrect()
    {
        SeedInventory();

        Assert.Equal(
            5, _service.GetCategoryStock().Count);
    }

    [Fact]
    public void CAT03_ProductCountIsCorrect()
    {
        SeedInventory();

        var result = _service.GetCategoryStock();

        Assert.Equal(
            6L, result.Sum(x => x.ProductCount));

        Assert.Equal(
            2L,
            result.Single(
                x => x.CategoryId == 1).ProductCount);
    }

    [Fact]
    public void CAT04_CategoryBalancesAreCorrect()
    {
        SeedInventory();

        var result = _service.GetCategoryStock();

        Assert.Equal(
            new long[] { 400, 250, 200, 100, 50 },
            result.Select(x => x.StockUnits).ToArray());
    }

    [Fact]
    public void CAT05_TotalStockIsCorrect()
    {
        SeedInventory();

        Assert.Equal(
            1000L,
            _service.GetCategoryStock()
                .Sum(x => x.StockUnits));
    }

    [Fact]
    public void CAT06_MultipleProductsAreAggregated()
    {
        SeedInventory();

        var electronics = _service.GetCategoryStock()
            .Single(x => x.CategoryId == 1);

        Assert.Equal("Electronics",
            electronics.CategoryName);

        Assert.Equal(2L, electronics.ProductCount);
        Assert.Equal(400L, electronics.StockUnits);

        Execute("""
            INSERT INTO StockMovements
                (ProductId, MovementType, Quantity)
            VALUES
                (1, 'IN', 50),
                (2, 'OUT', 25);
            """);

        electronics = _service.GetCategoryStock()
            .Single(x => x.CategoryId == 1);

        Assert.Equal(425L, electronics.StockUnits);
        Assert.Equal(2L, electronics.ProductCount);
    }

    [Fact]
    public void CAT07_InactiveProductsAreExcluded()
    {
        SeedInventory();

        Execute("""
            UPDATE Products
            SET IsActive = 0
            WHERE Id = 1;
            """);

        var result = _service.GetCategoryStock();

        var electronics =
            result.Single(x => x.CategoryId == 1);

        Assert.Equal(1L, electronics.ProductCount);
        Assert.Equal(160L, electronics.StockUnits);

        Assert.Equal(
            760L, result.Sum(x => x.StockUnits));

        Assert.Equal(
            5L, result.Sum(x => x.ProductCount));
    }

    [Fact]
    public void CAT08_InactiveCategoryRetainsActiveStock()
    {
        SeedInventory();

        Execute("""
            UPDATE Categories
            SET IsActive = 0
            WHERE Id = 1;
            """);

        var result = _service.GetCategoryStock();

        Assert.Equal(
            400L,
            result.Single(
                x => x.CategoryId == 1).StockUnits);

        Assert.Equal(
            1000L, result.Sum(x => x.StockUnits));
    }

    [Fact]
    public void CAT09_EmptyCategoriesAreExcluded()
    {
        SeedInventory();

        Execute("""
            INSERT INTO Categories (Id, Name)
            VALUES (6, 'Empty Category');
            """);

        var result = _service.GetCategoryStock();

        Assert.Equal(5, result.Count);

        Assert.DoesNotContain(
            result, x => x.CategoryId == 6);

        Execute("""
            UPDATE Products
            SET IsActive = 0
            WHERE CategoryId = 5;
            """);

        result = _service.GetCategoryStock();

        Assert.DoesNotContain(
            result, x => x.CategoryId == 5);
    }

    [Fact]
    public void CAT10_ProductWithoutMovementsReturnsZero()
    {
        SeedInventory();

        Execute("""
            INSERT INTO Categories (Id, Name)
            VALUES (6, 'New Category');

            INSERT INTO Products
                (Id, SKU, Name, CategoryId)
            VALUES
                (7, 'CAT-007', 'New Product', 6);
            """);

        var category = _service.GetCategoryStock()
            .Single(x => x.CategoryId == 6);

        Assert.Equal(1L, category.ProductCount);
        Assert.Equal(0L, category.StockUnits);
    }

    [Fact]
    public void CAT11_NegativeStockIsNotHidden()
    {
        SeedInventory();

        Execute("""
            INSERT INTO StockMovements
                (ProductId, MovementType, Quantity)
            VALUES (6, 'OUT', 100);
            """);

        var result = _service.GetCategoryStock();

        Assert.Equal(
            -50L,
            result.Single(
                x => x.CategoryId == 5).StockUnits);

        Assert.Equal(
            900L, result.Sum(x => x.StockUnits));
    }

    [Fact]
    public void CAT12_SortingIsDeterministic()
    {
        SeedInventory();

        var result = _service.GetCategoryStock();

        Assert.Equal(
            new long[] { 1, 2, 3, 4, 5 },
            result.Select(x => x.CategoryId).ToArray());

        Execute("""
            INSERT INTO StockMovements
                (ProductId, MovementType, Quantity)
            VALUES (6, 'IN', 50);
            """);

        result = _service.GetCategoryStock();

        Assert.Equal(
            new long[] { 1, 2, 3, 4, 5 },
            result.Select(x => x.CategoryId).ToArray());

        Assert.Equal(100L, result[3].StockUnits);
        Assert.Equal(100L, result[4].StockUnits);

        Assert.Equal(
            "Furniture", result[3].CategoryName);

        Assert.Equal(
            "Others", result[4].CategoryName);
    }

    [Fact]
    public void CAT13_MatchesDashboardSummary()
    {
        SeedInventory();

        Execute("""
            UPDATE Products
            SET IsActive = 0
            WHERE Id = 1;

            UPDATE Categories
            SET IsActive = 0
            WHERE Id = 2;
            """);

        var dashboard =
            new SqliteDashboardService(_factory);

        var summary = dashboard.GetSummary();
        var categories = _service.GetCategoryStock();

        Assert.Equal(
            summary.TotalProducts,
            categories.Sum(x => x.ProductCount));

        Assert.Equal(
            summary.StockUnits,
            categories.Sum(x => x.StockUnits));
    }

    [Fact]
    public void CAT14_ReadOnlyQueryPreservesDatabase()
    {
        SeedInventory();

        ReleaseCategoryDatabasePools();

        var before = SHA256.HashData(
            File.ReadAllBytes(_factory.DatabasePath));

        _service.GetCategoryStock();
        _service.GetCategoryStock();

        ReleaseCategoryDatabasePools();

        var after = SHA256.HashData(
            File.ReadAllBytes(_factory.DatabasePath));

        Assert.Equal(
            Convert.ToHexString(before),
            Convert.ToHexString(after));
    }

    private void ReleaseCategoryDatabasePools()
    {
        using (var connection = _factory.OpenConnection())
        {
            SqliteConnection.ClearPool(connection);
        }

        var readOnlyBuilder =
            new SqliteConnectionStringBuilder
            {
                DataSource = _factory.DatabasePath,
                Mode = SqliteOpenMode.ReadOnly,
                ForeignKeys = true,
                DefaultTimeout = 30
            };

        using (var connection =
            new SqliteConnection(
                readOnlyBuilder.ToString()))
        {
            SqliteConnection.ClearPool(connection);
        }
    }

    [Fact]
    public void CAT15_MissingDatabaseIsRejected()
    {
        var missingPath = Path.Combine(
            _folder, "missing.db");

        var factory =
            new SqliteConnectionFactory(missingPath);

        var service =
            new SqliteCategoryStockService(factory);

        Assert.Throws<SqliteException>(
            () => service.GetCategoryStock());

        Assert.False(File.Exists(missingPath));
    }

    public void Dispose()
    {
        using (var connection = _factory.OpenConnection())
        {
            SqliteConnection.ClearPool(connection);
        }

        var readOnlyBuilder =
            new SqliteConnectionStringBuilder
            {
                DataSource = _factory.DatabasePath,
                Mode = SqliteOpenMode.ReadOnly,
                ForeignKeys = true,
                DefaultTimeout = 30
            };

        using (var connection =
            new SqliteConnection(
                readOnlyBuilder.ToString()))
        {
            SqliteConnection.ClearPool(connection);
        }

        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }
}
