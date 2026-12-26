using Microsoft.Data.Sqlite;
using SIMS.Application.Inventory;
using SIMS.Infrastructure.Data;
using SIMS.Infrastructure.Inventory;
using Xunit;

namespace SIMS.Tests;

public sealed class CategoryServiceTests : IDisposable
{
    private readonly string _directory;
    private readonly string _databasePath;
    private readonly SqliteConnectionFactory _factory;
    private readonly SqliteCategoryService _service;

    public CategoryServiceTests()
    {
        _directory = Path.Combine(
            Path.GetTempPath(),
            "SIMS_CategoryServiceTests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_directory);

        _databasePath = Path.Combine(
            _directory, "sims.db");

        _factory = new SqliteConnectionFactory(
            _databasePath);

        new DatabaseInitializer(_factory).Initialize();

        _service = new SqliteCategoryService(_factory);
    }

    private long AddCategory(
        string name = "Electronics",
        string? description = null)
    {
        return _service.Create(
            new CategoryInput(name, description));
    }

    private void AddProduct(
        long categoryId,
        bool isActive)
    {
        using var connection =
            _factory.OpenConnection();

        using var command =
            connection.CreateCommand();

        command.CommandText = """
            INSERT INTO Products
                (SKU, Name, CategoryId, IsActive)
            VALUES
                ($sku, $name, $categoryId, $active);
            """;

        command.Parameters.AddWithValue(
            "$sku", Guid.NewGuid().ToString("N"));

        command.Parameters.AddWithValue(
            "$name", "Test Product");

        command.Parameters.AddWithValue(
            "$categoryId", categoryId);

        command.Parameters.AddWithValue(
            "$active", isActive ? 1 : 0);

        command.ExecuteNonQuery();
    }

    [Fact]
    public void CATM01_EmptyDatabaseReturnsEmptyList()
    {
        Assert.Empty(_service.GetCategories());
        Assert.Empty(_service.GetCategories(true));
    }

    [Fact]
    public void CATM02_CreateValidCategory()
    {
        var id = AddCategory(
            "Electronics", "Electronic devices");

        Assert.True(id > 0);

        var category = _service.GetById(id);

        Assert.NotNull(category);
        Assert.Equal("Electronics", category.Name);
        Assert.Equal(
            "Electronic devices", category.Description);
        Assert.True(category.IsActive);
    }

    [Fact]
    public void CATM03_TrimNameAndDescription()
    {
        var id = AddCategory(
            "  Furniture  ",
            "  Office furniture  ");

        var category = _service.GetById(id)!;

        Assert.Equal("Furniture", category.Name);
        Assert.Equal(
            "Office furniture", category.Description);
    }

    [Fact]
    public void CATM04_BlankDescriptionBecomesNull()
    {
        var id = AddCategory("Furniture", "   ");

        Assert.Null(
            _service.GetById(id)!.Description);
    }

    [Fact]
    public void CATM05_RejectEmptyName()
    {
        Assert.Throws<ArgumentException>(
            () => AddCategory("   "));

        Assert.Empty(_service.GetCategories(true));
    }

    [Fact]
    public void CATM06_RejectOversizedName()
    {
        Assert.Throws<ArgumentException>(
            () => AddCategory(new string('A', 101)));

        Assert.Empty(_service.GetCategories(true));
    }

    [Fact]
    public void CATM07_RejectOversizedDescription()
    {
        Assert.Throws<ArgumentException>(
            () => AddCategory(
                "Furniture",
                new string('A', 501)));

        Assert.Empty(_service.GetCategories(true));
    }

    [Fact]
    public void CATM08_RejectControlCharacters()
    {
        Assert.Throws<ArgumentException>(
            () => AddCategory("Office\nSupplies"));

        Assert.Throws<ArgumentException>(
            () => AddCategory("Furniture", "Text\0Data"));

        Assert.Empty(_service.GetCategories(true));
    }

    [Fact]
    public void CATM09_RejectDuplicateName()
    {
        AddCategory("Electronics");

        Assert.Throws<InvalidOperationException>(
            () => AddCategory("Electronics"));

        Assert.Single(_service.GetCategories(true));
    }

    [Fact]
    public void CATM10_RejectCaseInsensitiveDuplicate()
    {
        AddCategory("Electronics");

        Assert.Throws<InvalidOperationException>(
            () => AddCategory("electronics"));

        Assert.Single(_service.GetCategories(true));
    }

    [Fact]
    public void CATM11_GetByIdAndMissingCategory()
    {
        var id = AddCategory();

        Assert.Equal(id, _service.GetById(id)!.Id);

        Assert.Null(
            _service.GetById(long.MaxValue));
    }

    [Fact]
    public void CATM12_UpdateCategoryDetails()
    {
        var id = AddCategory();

        _service.Update(
            id,
            new CategoryInput(
                "Computer Accessories",
                "Updated description"));

        var category = _service.GetById(id)!;

        Assert.Equal(
            "Computer Accessories", category.Name);

        Assert.Equal(
            "Updated description", category.Description);

        Assert.True(category.IsActive);
    }

    [Fact]
    public void CATM13_UpdateRejectsDuplicateAndPreservesData()
    {
        AddCategory("Electronics");

        var id = AddCategory(
            "Furniture", "Original description");

        Assert.Throws<InvalidOperationException>(
            () => _service.Update(
                id,
                new CategoryInput(
                    "electronics", "Changed")));

        var category = _service.GetById(id)!;

        Assert.Equal("Furniture", category.Name);

        Assert.Equal(
            "Original description", category.Description);
    }

    [Fact]
    public void CATM14_SearchByNameAndDescription()
    {
        AddCategory("Electronics", "Digital devices");
        AddCategory("Furniture", "Office equipment");
        AddCategory("Stationery", "Writing supplies");

        Assert.Equal(
            "Electronics",
            Assert.Single(
                _service.GetCategories(
                    search: " ELECTRON ")).Name);

        Assert.Equal(
            "Furniture",
            Assert.Single(
                _service.GetCategories(
                    search: "equipment")).Name);

        Assert.Empty(
            _service.GetCategories(search: "Unknown"));
    }

    [Fact]
    public void CATM15_ActiveAndInactiveFiltering()
    {
        AddCategory("Electronics");

        var id = AddCategory("Furniture");

        _service.SetActive(id, false);

        Assert.Single(_service.GetCategories());

        Assert.Equal(
            2, _service.GetCategories(true).Count);

        Assert.Empty(
            _service.GetCategories(search: "Furniture"));

        Assert.Single(
            _service.GetCategories(
                true, "Furniture"));
    }

    [Fact]
    public void CATM16_DeactivateEmptyCategory()
    {
        var id = AddCategory();

        _service.SetActive(id, false);

        Assert.False(
            _service.GetById(id)!.IsActive);

        Assert.Empty(_service.GetCategories());

        Assert.Single(_service.GetCategories(true));
    }

    [Fact]
    public void CATM17_BlockDeactivationWithActiveProducts()
    {
        var id = AddCategory();

        AddProduct(id, true);

        Assert.Throws<InvalidOperationException>(
            () => _service.SetActive(id, false));

        Assert.True(
            _service.GetById(id)!.IsActive);
    }

    [Fact]
    public void CATM18_AllowDeactivationWithInactiveProducts()
    {
        var id = AddCategory();

        AddProduct(id, false);

        _service.SetActive(id, false);

        Assert.False(
            _service.GetById(id)!.IsActive);

        using var connection =
            _factory.OpenConnection();

        using var command =
            connection.CreateCommand();

        command.CommandText =
            "SELECT COUNT(*) FROM Products;";

        Assert.Equal(
            1L,
            Convert.ToInt64(command.ExecuteScalar()));
    }

    [Fact]
    public void CATM19_ReactivateCategory()
    {
        var id = AddCategory();

        _service.SetActive(id, false);
        _service.SetActive(id, true);

        Assert.True(
            _service.GetById(id)!.IsActive);

        Assert.Single(_service.GetCategories());
    }

    [Fact]
    public void CATM20_RejectInvalidAndMissingIds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.GetById(0));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.Update(
                -1, new CategoryInput("Valid", null)));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.SetActive(0, false));

        Assert.Throws<KeyNotFoundException>(
            () => _service.Update(
                999, new CategoryInput("Valid", null)));

        Assert.Throws<KeyNotFoundException>(
            () => _service.SetActive(999, false));
    }

    [Fact]
    public void CATM21_SqlInjectionInputTreatedAsData()
    {
        const string name =
            "Test'); DROP TABLE Categories; --";

        var id = AddCategory(name);

        Assert.Equal(
            name, _service.GetById(id)!.Name);

        AddCategory("Safe Category");

        Assert.Equal(
            2, _service.GetCategories(true).Count);

        Assert.Empty(
            _service.GetCategories(
                true, "' OR 1=1 --"));
    }

    [Fact]
    public void CATM22_MissingDatabaseIsNotCreated()
    {
        var missingPath = Path.Combine(
            _directory, "missing.db");

        var factory = new SqliteConnectionFactory(
            missingPath);

        var service = new SqliteCategoryService(factory);

        Assert.Throws<SqliteException>(
            () => service.GetCategories());

        Assert.Throws<SqliteException>(
            () => service.Create(
                new CategoryInput("Test", null)));

        Assert.False(File.Exists(missingPath));
    }

    [Fact]
    public void CATM23_PersistenceAndDatabaseIntegrity()
    {
        var id = AddCategory("Persistent Category");

        var reopened = new SqliteCategoryService(
            new SqliteConnectionFactory(_databasePath));

        Assert.Equal(
            "Persistent Category",
            reopened.GetById(id)!.Name);

        using var connection =
            _factory.OpenConnection();

        using var command =
            connection.CreateCommand();

        command.CommandText =
            "PRAGMA integrity_check;";

        Assert.Equal(
            "ok", command.ExecuteScalar()?.ToString());

        command.CommandText =
            "PRAGMA foreign_key_check;";

        using var reader = command.ExecuteReader();

        Assert.False(reader.Read());
    }

    [Fact]
    public void CATM24_ReadOnlyOperationsPreserveChecksum()
    {
        var id = AddCategory();

        ReleaseDatabasePools();

        var before = System.Security.Cryptography
            .SHA256.HashData(
                File.ReadAllBytes(_databasePath));

        _service.GetCategories();
        _service.GetCategories(true, "Electronics");
        _service.GetById(id);

        ReleaseDatabasePools();

        var after = System.Security.Cryptography
            .SHA256.HashData(
                File.ReadAllBytes(_databasePath));

        Assert.Equal(before, after);
    }

    [Fact]
    public void CATM25_InactiveNameRemainsReserved()
    {
        var id = AddCategory("Electronics");

        _service.SetActive(id, false);

        Assert.Throws<InvalidOperationException>(
            () => AddCategory(" electronics "));

        Assert.Single(_service.GetCategories(true));

        Assert.False(
            _service.GetById(id)!.IsActive);
    }

    private void ReleaseDatabasePools()
    {
        var modes = new[]
        {
            SqliteOpenMode.ReadWriteCreate,
            SqliteOpenMode.ReadWrite,
            SqliteOpenMode.ReadOnly
        };

        foreach (var mode in modes)
        {
            var builder =
                new SqliteConnectionStringBuilder
                {
                    DataSource = _databasePath,
                    Mode = mode,
                    ForeignKeys = true,
                    DefaultTimeout = 30
                };

            using var connection =
                new SqliteConnection(builder.ToString());

            SqliteConnection.ClearPool(connection);
        }
    }

    public void Dispose()
    {
        ReleaseDatabasePools();

        if (Directory.Exists(_directory))
        {
            Directory.Delete(
                _directory, recursive: true);
        }
    }
}
