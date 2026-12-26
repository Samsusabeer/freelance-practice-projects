using Microsoft.Data.Sqlite;
using SIMS.Infrastructure.Data;
using Xunit;

namespace SIMS.Tests;

public sealed class DatabaseTests : IDisposable
{
    private readonly string _folder;
    private readonly SqliteConnectionFactory _factory;
    private readonly DatabaseInitializer _initializer;

    public DatabaseTests()
    {
        _folder = Path.Combine(
            Path.GetTempPath(),
            "SIMS_Tests",
            Guid.NewGuid().ToString("N"));

        _factory = new SqliteConnectionFactory(
            Path.Combine(_folder, "test.db"));

        _initializer = new DatabaseInitializer(_factory);
        _initializer.Initialize();
    }

    private object? Scalar(string sql)
    {
        using var connection = _factory.OpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = sql;

        return command.ExecuteScalar();
    }

    private void Execute(string sql)
    {
        using var connection = _factory.OpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private void SeedCategory()
    {
        Execute("""
            INSERT INTO Categories (Id, Name)
            VALUES (1, 'Test Category');
            """);
    }

    private void SeedProduct()
    {
        SeedCategory();

        Execute("""
            INSERT INTO Products
                (Id, SKU, Name, CategoryId)
            VALUES
                (1, 'TEST-001', 'Test Product', 1);
            """);
    }

    [Fact]
    public void DB01_PhysicalDatabaseExists()
    {
        Assert.True(File.Exists(_factory.DatabasePath));
    }

    [Fact]
    public void DB02_AllTwelveTablesExist()
    {
        using var connection = _factory.OpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT name FROM sqlite_master
            WHERE type = 'table'
            AND name NOT LIKE 'sqlite_%'
            ORDER BY name;
            """;

        using var reader = command.ExecuteReader();

        var actual = new List<string>();

        while (reader.Read())
            actual.Add(reader.GetString(0));

        string[] expected =
        [
            "AuditLogs",
            "Categories",
            "Products",
            "PurchaseItems",
            "Purchases",
            "SaleItems",
            "Sales",
            "SchemaVersions",
            "Settings",
            "StockMovements",
            "Suppliers",
            "Users"
        ];

        Assert.Equal(expected, actual.ToArray());
    }

    [Fact]
    public void DB03_SchemaVersionIsOne()
    {
        Assert.Equal(1L, Convert.ToInt64(
            Scalar("SELECT MAX(Version) FROM SchemaVersions;")));
    }

    [Fact]
    public void DB04_InitializationIsRepeatable()
    {
        SeedCategory();

        _initializer.Initialize();
        _initializer.Initialize();

        Assert.Equal(1L, Convert.ToInt64(
            Scalar("SELECT COUNT(*) FROM SchemaVersions;")));

        Assert.Equal(1L, Convert.ToInt64(
            Scalar("SELECT COUNT(*) FROM Categories;")));
    }

    [Fact]
    public void DB05_InvalidForeignKeyIsBlocked()
    {
        Assert.Equal(1L, Convert.ToInt64(
            Scalar("PRAGMA foreign_keys;")));

        var error = Assert.Throws<SqliteException>(() =>
            Execute("""
                INSERT INTO Products (SKU, Name, CategoryId)
                VALUES ('INVALID', 'Invalid Product', 999);
                """));

        Assert.Equal(787, error.SqliteExtendedErrorCode);
    }

    [Fact]
    public void DB06_DuplicateSkuIsBlocked()
    {
        SeedProduct();

        var error = Assert.Throws<SqliteException>(() =>
            Execute("""
                INSERT INTO Products (SKU, Name, CategoryId)
                VALUES ('test-001', 'Duplicate Product', 1);
                """));

        Assert.Equal(2067, error.SqliteExtendedErrorCode);
    }

    [Fact]
    public void DB07_NegativePriceIsBlocked()
    {
        SeedCategory();

        var error = Assert.Throws<SqliteException>(() =>
            Execute("""
                INSERT INTO Products
                    (SKU, Name, CategoryId, CostPriceMinor)
                VALUES
                    ('NEG-001', 'Negative Price', 1, -100);
                """));

        Assert.Equal(275, error.SqliteExtendedErrorCode);
    }

    [Fact]
    public void DB08_ZeroStockQuantityIsBlocked()
    {
        SeedProduct();

        var error = Assert.Throws<SqliteException>(() =>
            Execute("""
                INSERT INTO StockMovements
                    (ProductId, MovementType, Quantity)
                VALUES (1, 'IN', 0);
                """));

        Assert.Equal(275, error.SqliteExtendedErrorCode);
    }

    [Fact]
    public void DB09_TransactionRollbackWorks()
    {
        using (var connection = _factory.OpenConnection())
        using (var transaction = connection.BeginTransaction())
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;

            command.CommandText = """
                INSERT INTO Categories (Name)
                VALUES ('Rollback Category');
                """;

            command.ExecuteNonQuery();

            transaction.Rollback();
        }

        Assert.Equal(0L, Convert.ToInt64(
            Scalar("SELECT COUNT(*) FROM Categories;")));
    }

    [Fact]
    public void DB10_DatabaseIntegrityIsValid()
    {
        Assert.Equal("ok", Scalar("PRAGMA integrity_check;"));

        using var connection = _factory.OpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = "PRAGMA foreign_key_check;";

        using var reader = command.ExecuteReader();

        Assert.False(reader.Read());
    }

    [Fact]
    public void DB11_DataPersistsAcrossConnections()
    {
        SeedProduct();

        var reopenedFactory = new SqliteConnectionFactory(
            _factory.DatabasePath);

        using var connection = reopenedFactory.OpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Name FROM Products
            WHERE SKU = 'TEST-001';
            """;

        Assert.Equal("Test Product", command.ExecuteScalar());
    }

    [Fact]
    public void DB12_NewerSchemaVersionIsRejected()
    {
        Execute("INSERT INTO SchemaVersions (Version) VALUES (99);");

        Assert.Throws<InvalidOperationException>(
            () => _initializer.Initialize());
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }
}
