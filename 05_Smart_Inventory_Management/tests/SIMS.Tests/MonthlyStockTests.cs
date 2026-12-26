using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using SIMS.Application.Dashboard;
using SIMS.Infrastructure.Data;
using SIMS.Infrastructure.Dashboard;
using Xunit;

namespace SIMS.Tests;

public sealed class MonthlyStockTests : IDisposable
{
    private readonly string _folder;
    private readonly SqliteConnectionFactory _factory;
    private readonly SqliteMonthlyStockService _service;

    private static readonly DateOnly ReferenceDate =
        new(2026, 12, 26);

    public MonthlyStockTests()
    {
        _folder = Path.Combine(
            Path.GetTempPath(),
            "SIMS_MonthlyStockTests",
            Guid.NewGuid().ToString("N"));

        _factory = new SqliteConnectionFactory(
            Path.Combine(_folder, "monthly_test.db"));

        new DatabaseInitializer(_factory).Initialize();

        _service = new SqliteMonthlyStockService(
            _factory);

        Execute("""
            INSERT INTO Categories (Id, Name)
            VALUES (1, 'Electronics');

            INSERT INTO Products
                (Id, SKU, Name, CategoryId)
            VALUES
                (1, 'TEST-001', 'Test Product', 1);
            """);
    }

    private void Execute(string sql)
    {
        using var connection = _factory.OpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private void AddMovement(
        DateTime localDate,
        string movementType,
        long quantity)
    {
        var utc = DateTime.SpecifyKind(
            localDate,
            DateTimeKind.Local).ToUniversalTime();

        using var connection = _factory.OpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
            INSERT INTO StockMovements
                (ProductId, MovementType, Quantity, CreatedAt)
            VALUES
                (1, $type, $quantity, $createdAt);
            """;

        command.Parameters.AddWithValue(
            "$type", movementType);

        command.Parameters.AddWithValue(
            "$quantity", quantity);

        command.Parameters.AddWithValue(
            "$createdAt",
            utc.ToString(
                "yyyy-MM-dd HH:mm:ss",
                CultureInfo.InvariantCulture));

        command.ExecuteNonQuery();
    }

    private void SeedMonth(
        int month,
        long stockIn,
        long stockOut)
    {
        var date = new DateTime(
            2026, month, 15, 12, 0, 0);

        AddMovement(date, "IN", stockIn);
        AddMovement(date, "OUT", stockOut);
    }

    private void SeedMovements()
    {
        SeedMonth(7, 80, 45);
        SeedMonth(8, 120, 85);
        SeedMonth(10, 160, 110);
        SeedMonth(11, 140, 95);
        SeedMonth(12, 190, 150);
    }

    [Fact]
    public void MONTH01_EmptyMovementsReturnZero()
    {
        var result =
            _service.GetMonthlyMovements(ReferenceDate);

        Assert.Equal(6, result.Count);

        Assert.All(result, item =>
        {
            Assert.Equal(0L, item.StockIn);
            Assert.Equal(0L, item.StockOut);
        });
    }

    [Fact]
    public void MONTH02_DefaultSixMonthsAreCorrect()
    {
        var result =
            _service.GetMonthlyMovements(ReferenceDate);

        Assert.Equal(6, result.Count);

        Assert.Equal(
            new DateOnly(2026, 7, 1),
            result[0].Month);

        Assert.Equal(
            new DateOnly(2026, 12, 1),
            result[5].Month);

        for (var i = 0; i < result.Count; i++)
        {
            Assert.Equal(
                new DateOnly(2026, 7, 1).AddMonths(i),
                result[i].Month);
        }
    }

    [Fact]
    public void MONTH03_StockInTotalsAreCorrect()
    {
        SeedMovements();

        var result =
            _service.GetMonthlyMovements(ReferenceDate);

        Assert.Equal(
            new long[] { 80, 120, 0, 160, 140, 190 },
            result.Select(x => x.StockIn).ToArray());

        Assert.Equal(
            690L, result.Sum(x => x.StockIn));
    }

    [Fact]
    public void MONTH04_StockOutTotalsAreCorrect()
    {
        SeedMovements();

        var result =
            _service.GetMonthlyMovements(ReferenceDate);

        Assert.Equal(
            new long[] { 45, 85, 0, 110, 95, 150 },
            result.Select(x => x.StockOut).ToArray());

        Assert.Equal(
            485L, result.Sum(x => x.StockOut));
    }

    [Fact]
    public void MONTH05_MissingMonthsReturnZero()
    {
        SeedMovements();

        var september = _service
            .GetMonthlyMovements(ReferenceDate)
            .Single(x =>
                x.Month == new DateOnly(2026, 9, 1));

        Assert.Equal(0L, september.StockIn);
        Assert.Equal(0L, september.StockOut);
    }

    [Fact]
    public void MONTH06_OutsideRangeIsExcluded()
    {
        SeedMovements();

        AddMovement(
            new DateTime(2026, 6, 30, 12, 0, 0),
            "IN", 999);

        AddMovement(
            new DateTime(2027, 1, 1, 12, 0, 0),
            "OUT", 999);

        var result =
            _service.GetMonthlyMovements(ReferenceDate);

        Assert.Equal(
            690L, result.Sum(x => x.StockIn));

        Assert.Equal(
            485L, result.Sum(x => x.StockOut));
    }

    [Fact]
    public void MONTH07_MultipleMovementsAreAggregated()
    {
        SeedMovements();

        AddMovement(
            new DateTime(2026, 12, 20, 12, 0, 0),
            "IN", 30);

        AddMovement(
            new DateTime(2026, 12, 21, 12, 0, 0),
            "OUT", 20);

        var december = _service
            .GetMonthlyMovements(ReferenceDate)
            .Last();

        Assert.Equal(220L, december.StockIn);
        Assert.Equal(170L, december.StockOut);
    }

    [Fact]
    public void MONTH08_YearTransitionIsCorrect()
    {
        AddMovement(
            new DateTime(2026, 12, 15, 12, 0, 0),
            "IN", 100);

        AddMovement(
            new DateTime(2027, 1, 15, 12, 0, 0),
            "OUT", 40);

        var result = _service.GetMonthlyMovements(
            new DateOnly(2027, 1, 20), 2);

        Assert.Equal(
            new MonthlyStockMovement(
                new DateOnly(2026, 12, 1), 100, 0),
            result[0]);

        Assert.Equal(
            new MonthlyStockMovement(
                new DateOnly(2027, 1, 1), 0, 40),
            result[1]);
    }

    [Fact]
    public void MONTH09_CustomRangeIsSupported()
    {
        SeedMovements();

        var result = _service.GetMonthlyMovements(
            ReferenceDate, 3);

        Assert.Equal(3, result.Count);

        Assert.Equal(
            new DateOnly(2026, 10, 1),
            result[0].Month);

        Assert.Equal(
            490L, result.Sum(x => x.StockIn));

        Assert.Equal(
            355L, result.Sum(x => x.StockOut));

        Assert.Single(
            _service.GetMonthlyMovements(
                ReferenceDate, 1));

        Assert.Equal(
            24,
            _service.GetMonthlyMovements(
                ReferenceDate, 24).Count);
    }

    [Fact]
    public void MONTH10_InvalidRangesAreRejected()
    {
        foreach (var months in new[] { -1, 0, 25 })
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => _service.GetMonthlyMovements(
                    ReferenceDate, months));
        }
    }

    [Fact]
    public void MONTH11_ReadOnlyQueryPreservesDatabase()
    {
        SeedMovements();

        SqliteConnection.ClearAllPools();

        var before = SHA256.HashData(
            File.ReadAllBytes(_factory.DatabasePath));

        _service.GetMonthlyMovements(ReferenceDate);
        _service.GetMonthlyMovements(ReferenceDate);

        SqliteConnection.ClearAllPools();

        var after = SHA256.HashData(
            File.ReadAllBytes(_factory.DatabasePath));

        Assert.Equal(
            Convert.ToHexString(before),
            Convert.ToHexString(after));
    }

    [Fact]
    public void MONTH12_MissingDatabaseIsRejected()
    {
        var missingPath = Path.Combine(
            _folder, "missing.db");

        var factory =
            new SqliteConnectionFactory(missingPath);

        var service =
            new SqliteMonthlyStockService(factory);

        Assert.Throws<SqliteException>(
            () => service.GetMonthlyMovements(
                ReferenceDate));

        Assert.False(File.Exists(missingPath));
    }

    [Fact]
    public void MONTH13_LocalMonthBoundariesAreCorrect()
    {
        AddMovement(
            new DateTime(2026, 6, 30, 23, 59, 59),
            "IN", 999);

        AddMovement(
            new DateTime(2026, 7, 1, 0, 0, 0),
            "IN", 10);

        AddMovement(
            new DateTime(2026, 7, 31, 23, 59, 59),
            "OUT", 3);

        AddMovement(
            new DateTime(2026, 8, 1, 0, 0, 0),
            "IN", 20);

        AddMovement(
            new DateTime(2026, 12, 31, 23, 59, 59),
            "IN", 30);

        AddMovement(
            new DateTime(2027, 1, 1, 0, 0, 0),
            "IN", 999);

        var result =
            _service.GetMonthlyMovements(ReferenceDate);

        Assert.Equal(10L, result[0].StockIn);
        Assert.Equal(3L, result[0].StockOut);
        Assert.Equal(20L, result[1].StockIn);
        Assert.Equal(30L, result[5].StockIn);

        Assert.Equal(
            60L, result.Sum(x => x.StockIn));
    }

    [Fact]
    public void MONTH14_InactiveProductHistoryIsRetained()
    {
        SeedMovements();

        Execute("""
            UPDATE Products
            SET IsActive = 0
            WHERE Id = 1;
            """);

        var result =
            _service.GetMonthlyMovements(ReferenceDate);

        Assert.Equal(
            690L, result.Sum(x => x.StockIn));

        Assert.Equal(
            485L, result.Sum(x => x.StockOut));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }
}
