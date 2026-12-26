using Microsoft.Data.Sqlite;
using SIMS.Application.Inventory;
using SIMS.Infrastructure.Data;
using SIMS.Infrastructure.Inventory;
using SIMS.Infrastructure.Dashboard;
using System.Security.Cryptography;
using Xunit;

namespace SIMS.Tests;

public sealed class SupplierServiceTests : IDisposable
{
    private readonly string _directory;
    private readonly string _database;
    private readonly SqliteConnectionFactory _factory;
    private readonly SqliteSupplierService _service;

    public SupplierServiceTests()
    {
        _directory = Path.Combine(
            Path.GetTempPath(),
            "SIMS_SupplierTests",
            Guid.NewGuid().ToString("N"));

        _database = Path.Combine(
            _directory, "supplier_test.db");

        _factory = new SqliteConnectionFactory(_database);

        new DatabaseInitializer(_factory).Initialize();

        _service = new SqliteSupplierService(_factory);
    }

    private static SupplierInput Input(
        string name = "Alpha Supplies",
        string? phone = "+974 5555 0101",
        string? email = "sales@example.com",
        string? address = "Test Business Address")
    {
        return new SupplierInput(
            name, phone, email, address);
    }

    private void ClearPools()
    {
        foreach (var mode in new[]
        {
            SqliteOpenMode.ReadWriteCreate,
            SqliteOpenMode.ReadWrite,
            SqliteOpenMode.ReadOnly
        })
        {
            using var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = _database,
                    Mode = mode,
                    ForeignKeys = true,
                    DefaultTimeout = 30
                }.ToString());

            SqliteConnection.ClearPool(connection);
        }
    }

    private string HashDatabase()
    {
        ClearPools();

        return Convert.ToHexString(
            SHA256.HashData(
                File.ReadAllBytes(_database)));
    }

    [Fact]
    public void SUP01_EmptyDatabase()
    {
        Assert.Empty(_service.GetSuppliers());
    }

    [Fact]
    public void SUP02_CreateSupplier()
    {
        var id = _service.Create(Input());

        Assert.True(id > 0);

        var supplier = _service.GetById(id);

        Assert.NotNull(supplier);
        Assert.Equal("Alpha Supplies", supplier.Name);
        Assert.Equal("+974 5555 0101", supplier.Phone);
        Assert.Equal("sales@example.com", supplier.Email);
        Assert.Equal("Test Business Address", supplier.Address);
        Assert.True(supplier.IsActive);
    }

    [Fact]
    public void SUP03_TrimInput()
    {
        var id = _service.Create(
            Input("  Alpha Supplies  ",
                "  12345  ",
                "  sales@example.com  ",
                "  Test Address  "));

        var supplier = _service.GetById(id)!;

        Assert.Equal("Alpha Supplies", supplier.Name);
        Assert.Equal("12345", supplier.Phone);
        Assert.Equal("sales@example.com", supplier.Email);
        Assert.Equal("Test Address", supplier.Address);
    }

    [Fact]
    public void SUP04_OptionalFieldsBecomeNull()
    {
        var id = _service.Create(
            Input("Alpha", " ", "", null));

        var supplier = _service.GetById(id)!;

        Assert.Null(supplier.Phone);
        Assert.Null(supplier.Email);
        Assert.Null(supplier.Address);
    }

    [Fact]
    public void SUP05_RejectBlankName()
    {
        Assert.Throws<ArgumentException>(
            () => _service.Create(Input("   ")));

        Assert.Empty(_service.GetSuppliers(true));
    }

    [Fact]
    public void SUP06_RejectInvalidEmail()
    {
        Assert.Throws<ArgumentException>(
            () => _service.Create(
                Input(email: "invalid-email")));

        Assert.Empty(_service.GetSuppliers(true));
    }

    [Fact]
    public void SUP07_RejectInvalidLengthsAndControls()
    {
        Assert.Throws<ArgumentException>(
            () => _service.Create(
                Input(new string('A', 151))));

        Assert.Throws<ArgumentException>(
            () => _service.Create(
                Input(phone: new string('1', 51))));

        Assert.Throws<ArgumentException>(
            () => _service.Create(
                Input(email: new string('a', 255))));

        Assert.Throws<ArgumentException>(
            () => _service.Create(
                Input(address: new string('A', 501))));

        Assert.Throws<ArgumentException>(
            () => _service.Create(
                Input("Alpha\0Supplies")));

        Assert.Empty(_service.GetSuppliers(true));
    }

    [Fact]
    public void SUP08_GetById()
    {
        var id = _service.Create(Input());

        Assert.Equal(id, _service.GetById(id)!.Id);
        Assert.Null(_service.GetById(id + 100));
    }

    [Fact]
    public void SUP09_SearchByName()
    {
        _service.Create(Input("Alpha Supplies"));
        _service.Create(Input("Beta Trading"));

        var result = _service.GetSuppliers(
            search: "ALPHA");

        Assert.Single(result);
        Assert.Equal("Alpha Supplies", result[0].Name);
    }

    [Fact]
    public void SUP10_SearchByPhone()
    {
        _service.Create(Input("Alpha", "123456"));
        _service.Create(Input("Beta", "987654"));

        var result = _service.GetSuppliers(
            search: "3456");

        Assert.Single(result);
        Assert.Equal("Alpha", result[0].Name);
    }

    [Fact]
    public void SUP11_SearchByEmailAndAddress()
    {
        _service.Create(Input(
            "Alpha",
            email: "alpha@example.com",
            address: "North Industrial Area"));

        _service.Create(Input(
            "Beta",
            email: "beta@example.com",
            address: "South Industrial Area"));

        Assert.Equal("Alpha",
            Assert.Single(
                _service.GetSuppliers(
                    search: "ALPHA@EXAMPLE")).Name);

        Assert.Equal("Beta",
            Assert.Single(
                _service.GetSuppliers(
                    search: "South")).Name);
    }

    [Fact]
    public void SUP12_FilterAndSortSuppliers()
    {
        _service.Create(Input("Zulu"));
        _service.Create(Input("Alpha"));

        var id = _service.Create(Input("Beta"));

        _service.SetActive(id, false);

        Assert.Equal(
            new[] { "Alpha", "Zulu" },
            _service.GetSuppliers()
                .Select(x => x.Name).ToArray());

        Assert.Equal(
            new[] { "Alpha", "Beta", "Zulu" },
            _service.GetSuppliers(true)
                .Select(x => x.Name).ToArray());

        Assert.Empty(_service.GetSuppliers(
            search: "Beta"));

        Assert.Single(_service.GetSuppliers(
            true, "Beta"));
    }

    [Fact]
    public void SUP13_UpdateSupplier()
    {
        var id = _service.Create(Input());

        _service.Update(id, Input(
            "Updated Supplier",
            "999999",
            "updated@example.com",
            "Updated Address"));

        var supplier = _service.GetById(id)!;

        Assert.Equal("Updated Supplier", supplier.Name);
        Assert.Equal("999999", supplier.Phone);
        Assert.Equal("updated@example.com", supplier.Email);
        Assert.Equal("Updated Address", supplier.Address);
        Assert.True(supplier.IsActive);
    }

    [Fact]
    public void SUP14_UpdateMissingSupplier()
    {
        Assert.Throws<KeyNotFoundException>(
            () => _service.Update(999, Input()));
    }

    [Fact]
    public void SUP15_InvalidUpdatePreservesRecord()
    {
        var id = _service.Create(Input());

        var before = _service.GetById(id);

        Assert.Throws<ArgumentException>(
            () => _service.Update(
                id, Input(" ")));

        Assert.Equal(before, _service.GetById(id));
    }

    [Fact]
    public void SUP16_DeactivateSupplier()
    {
        var id = _service.Create(Input());

        _service.SetActive(id, false);

        Assert.Empty(_service.GetSuppliers());
        Assert.False(_service.GetById(id)!.IsActive);
        Assert.Single(_service.GetSuppliers(true));
    }

    [Fact]
    public void SUP17_ReactivateSupplier()
    {
        var id = _service.Create(Input());

        _service.SetActive(id, false);
        _service.SetActive(id, true);

        Assert.True(_service.GetById(id)!.IsActive);
        Assert.Single(_service.GetSuppliers());
    }

    [Fact]
    public void SUP18_UpdateInactiveSupplier()
    {
        var id = _service.Create(Input());

        _service.SetActive(id, false);

        _service.Update(id, Input("Updated Inactive"));

        var supplier = _service.GetById(id)!;

        Assert.Equal("Updated Inactive", supplier.Name);
        Assert.False(supplier.IsActive);
    }

    [Fact]
    public void SUP19_RejectInvalidAndMissingIds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.GetById(0));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.Update(-1, Input()));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.SetActive(0, false));

        Assert.Throws<KeyNotFoundException>(
            () => _service.SetActive(999, false));
    }

    [Fact]
    public void SUP20_DuplicateNamesAllowed()
    {
        var first = _service.Create(Input("Alpha"));
        var second = _service.Create(Input("Alpha"));

        Assert.NotEqual(first, second);
        Assert.Equal(2, _service.GetSuppliers().Count);
    }

    [Fact]
    public void SUP21_ParameterizedSqlProtection()
    {
        const string value =
            "Supplier'); DROP TABLE Suppliers; --";

        var id = _service.Create(Input(value));

        Assert.Equal(value, _service.GetById(id)!.Name);

        Assert.Empty(_service.GetSuppliers(
            search: "' OR 1=1 --"));

        Assert.Single(_service.GetSuppliers());
    }

    [Fact]
    public void SUP22_MissingDatabaseNotCreated()
    {
        var missing = Path.Combine(
            _directory, "missing.db");

        var service = new SqliteSupplierService(
            new SqliteConnectionFactory(missing));

        Assert.Throws<SqliteException>(
            () => service.GetSuppliers());

        Assert.Throws<SqliteException>(
            () => service.Create(Input()));

        Assert.False(File.Exists(missing));
    }

    [Fact]
    public void SUP23_PersistenceAndReadOnlyIntegrity()
    {
        var id = _service.Create(Input());

        ClearPools();

        var before = HashDatabase();

        var reopened = new SqliteSupplierService(
            new SqliteConnectionFactory(_database));

        Assert.Equal("Alpha Supplies",
            reopened.GetById(id)!.Name);

        Assert.Single(reopened.GetSuppliers());

        var after = HashDatabase();

        Assert.Equal(before, after);
    }

    [Fact]
    public void SUP24_DeactivationPreservesPurchaseHistory()
    {
        var id = _service.Create(Input());

        using (var connection = _factory.OpenConnection())
        {
            using var command = connection.CreateCommand();

            command.CommandText = """
                INSERT INTO Purchases
                    (ReferenceNo, SupplierId, PurchaseDate)
                VALUES
                    ('TEST-PUR-001', $id, '2026-12-26');
                """;

            command.Parameters.AddWithValue("$id", id);

            Assert.Equal(1, command.ExecuteNonQuery());
        }

        _service.SetActive(id, false);

        Assert.False(_service.GetById(id)!.IsActive);

        using var verify = _factory.OpenConnection();
        using var check = verify.CreateCommand();

        check.CommandText = """
            SELECT COUNT(*)
            FROM Purchases
            WHERE SupplierId = $id;
            """;

        check.Parameters.AddWithValue("$id", id);

        Assert.Equal(1L,
            Convert.ToInt64(check.ExecuteScalar()));

        check.Parameters.Clear();

        check.CommandText = "PRAGMA integrity_check;";

        Assert.Equal("ok",
            Convert.ToString(check.ExecuteScalar()));

        check.CommandText = "PRAGMA foreign_key_check;";

        using var reader = check.ExecuteReader();

        Assert.False(reader.Read());
    }

    [Fact]
    public void SUP25_DashboardSupplierCount()
    {
        var dashboard =
            new SqliteDashboardService(_factory);

        Assert.Equal(0L,
            dashboard.GetSummary().TotalSuppliers);

        var first = _service.Create(Input("Alpha"));

        _service.Create(Input("Beta"));

        Assert.Equal(2L,
            dashboard.GetSummary().TotalSuppliers);

        _service.SetActive(first, false);

        Assert.Equal(1L,
            dashboard.GetSummary().TotalSuppliers);

        _service.SetActive(first, true);

        Assert.Equal(2L,
            dashboard.GetSummary().TotalSuppliers);
    }

    public void Dispose()
    {
        ClearPools();

        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }
}
