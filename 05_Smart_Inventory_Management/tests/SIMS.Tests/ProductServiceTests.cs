using Microsoft.Data.Sqlite;
using SIMS.Application.Inventory;
using SIMS.Infrastructure.Data;
using SIMS.Infrastructure.Inventory;
using SIMS.Infrastructure.Dashboard;
using Xunit;

namespace SIMS.Tests;

public sealed class ProductServiceTests : IDisposable
{
    private readonly string _directory;
    private readonly string _databasePath;
    private readonly SqliteConnectionFactory _factory;
    private readonly SqliteProductService _service;
    private readonly SqliteCategoryService _categories;
    private readonly long _categoryId;

    public ProductServiceTests()
    {
        _directory = Path.Combine(
            Path.GetTempPath(),
            "SIMS_ProductServiceTests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_directory);

        _databasePath = Path.Combine(
            _directory, "sims.db");

        _factory = new SqliteConnectionFactory(
            _databasePath);

        new DatabaseInitializer(_factory).Initialize();

        _service = new SqliteProductService(_factory);

        _categories = new SqliteCategoryService(_factory);

        _categoryId = _categories.Create(
            new CategoryInput("Electronics", null));
    }

    private ProductInput Input(
        string sku = "PR001",
        string name = "Laptop",
        long? categoryId = null,
        string unit = "PCS",
        long cost = 100000,
        long selling = 150000,
        long reorder = 10)
    {
        return new ProductInput(
            sku,
            name,
            categoryId ?? _categoryId,
            unit,
            cost,
            selling,
            reorder);
    }

    private long AddProduct(
        string sku = "PR001",
        string name = "Laptop",
        long? categoryId = null,
        long reorder = 10)
    {
        return _service.Create(
            Input(
                sku,
                name,
                categoryId,
                reorder: reorder));
    }

    private void AddMovement(
        long productId,
        string type,
        long quantity)
    {
        using var connection =
            _factory.OpenConnection();

        using var command =
            connection.CreateCommand();

        command.CommandText = """
            INSERT INTO StockMovements
                (ProductId, MovementType, Quantity)
            VALUES
                ($id, $type, $quantity);
            """;

        command.Parameters.AddWithValue(
            "$id", productId);

        command.Parameters.AddWithValue(
            "$type", type);

        command.Parameters.AddWithValue(
            "$quantity", quantity);

        command.ExecuteNonQuery();
    }

    [Fact]
    public void PRD01_EmptyDatabaseReturnsEmptyProducts()
    {
        Assert.Empty(_service.GetProducts());
        Assert.Empty(_service.GetProducts(true));
    }

    [Fact]
    public void PRD02_CreateValidProduct()
    {
        var id = AddProduct();

        Assert.True(id > 0);

        var product = _service.GetById(id);

        Assert.NotNull(product);
        Assert.Equal("PR001", product.SKU);
        Assert.Equal("Laptop", product.Name);
        Assert.Equal(_categoryId, product.CategoryId);
        Assert.Equal("Electronics", product.CategoryName);
        Assert.Equal("PCS", product.Unit);
        Assert.Equal(100000L, product.CostPriceMinor);
        Assert.Equal(150000L, product.SellingPriceMinor);
        Assert.Equal(10L, product.ReorderLevel);
        Assert.Equal(0L, product.StockUnits);
        Assert.True(product.IsActive);
        Assert.True(product.IsLowStock);
    }

    [Fact]
    public void PRD03_NormalizeProductInput()
    {
        var id = _service.Create(
            Input(
                sku: "  PR001  ",
                name: "  Laptop  ",
                unit: " pcs "));

        var product = _service.GetById(id)!;

        Assert.Equal("PR001", product.SKU);
        Assert.Equal("Laptop", product.Name);
        Assert.Equal("PCS", product.Unit);
    }

    [Fact]
    public void PRD04_RejectBlankRequiredFields()
    {
        Assert.Throws<ArgumentException>(
            () => _service.Create(Input(sku: " ")));

        Assert.Throws<ArgumentException>(
            () => _service.Create(Input(name: " ")));

        Assert.Throws<ArgumentException>(
            () => _service.Create(Input(unit: " ")));

        Assert.Empty(_service.GetProducts(true));
    }

    [Fact]
    public void PRD05_RejectOversizedFields()
    {
        Assert.Throws<ArgumentException>(
            () => _service.Create(
                Input(sku: new string('A', 51))));

        Assert.Throws<ArgumentException>(
            () => _service.Create(
                Input(name: new string('A', 151))));

        Assert.Throws<ArgumentException>(
            () => _service.Create(
                Input(unit: new string('A', 21))));

        Assert.Empty(_service.GetProducts(true));
    }

    [Fact]
    public void PRD06_RejectControlCharacters()
    {
        Assert.Throws<ArgumentException>(
            () => _service.Create(
                Input(sku: "PR\0001")));

        Assert.Throws<ArgumentException>(
            () => _service.Create(
                Input(name: "Laptop\nComputer")));

        Assert.Throws<ArgumentException>(
            () => _service.Create(
                Input(unit: "P\tCS")));

        Assert.Empty(_service.GetProducts(true));
    }

    [Fact]
    public void PRD07_RejectNegativeCostPrice()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.Create(Input(cost: -1)));

        Assert.Empty(_service.GetProducts(true));
    }

    [Fact]
    public void PRD08_RejectNegativeSellingPrice()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.Create(Input(selling: -1)));

        Assert.Empty(_service.GetProducts(true));
    }

    [Fact]
    public void PRD09_RejectNegativeReorderLevel()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.Create(Input(reorder: -1)));

        Assert.Empty(_service.GetProducts(true));
    }

    [Fact]
    public void PRD10_AllowZeroPricesAndReorderLevel()
    {
        var id = _service.Create(
            Input(cost: 0, selling: 0, reorder: 0));

        var product = _service.GetById(id)!;

        Assert.Equal(0L, product.CostPriceMinor);
        Assert.Equal(0L, product.SellingPriceMinor);
        Assert.Equal(0L, product.ReorderLevel);
        Assert.True(product.IsLowStock);
    }

    [Fact]
    public void PRD11_RejectDuplicateSku()
    {
        AddProduct();

        Assert.Throws<InvalidOperationException>(
            () => AddProduct());

        Assert.Single(_service.GetProducts(true));
    }

    [Fact]
    public void PRD12_RejectCaseInsensitiveDuplicateSku()
    {
        AddProduct("PR001");

        Assert.Throws<InvalidOperationException>(
            () => AddProduct("pr001"));

        Assert.Single(_service.GetProducts(true));
    }

    [Fact]
    public void PRD13_RejectInvalidAndMissingCategory()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.Create(
                Input(categoryId: 0)));

        Assert.Throws<KeyNotFoundException>(
            () => _service.Create(
                Input(categoryId: long.MaxValue)));

        Assert.Empty(_service.GetProducts(true));
    }

    [Fact]
    public void PRD14_RejectInactiveCategory()
    {
        _categories.SetActive(_categoryId, false);

        Assert.Throws<InvalidOperationException>(
            () => AddProduct());

        Assert.Empty(_service.GetProducts(true));
    }

    [Fact]
    public void PRD15_GetProductById()
    {
        var id = AddProduct();

        Assert.Equal(
            id, _service.GetById(id)!.Id);

        Assert.Null(
            _service.GetById(long.MaxValue));
    }

    [Fact]
    public void PRD16_UpdateProductDetails()
    {
        var id = AddProduct();

        var newCategory = _categories.Create(
            new CategoryInput("Accessories", null));

        _service.Update(
            id,
            Input(
                sku: "PR002",
                name: "Laptop Pro",
                categoryId: newCategory,
                unit: "BOX",
                cost: 200000,
                selling: 250000,
                reorder: 20));

        var product = _service.GetById(id)!;

        Assert.Equal("PR002", product.SKU);
        Assert.Equal("Laptop Pro", product.Name);
        Assert.Equal(newCategory, product.CategoryId);
        Assert.Equal("Accessories", product.CategoryName);
        Assert.Equal("BOX", product.Unit);
        Assert.Equal(200000L, product.CostPriceMinor);
        Assert.Equal(250000L, product.SellingPriceMinor);
        Assert.Equal(20L, product.ReorderLevel);
        Assert.True(product.IsActive);
    }

    [Fact]
    public void PRD17_UpdateDuplicateSkuPreservesData()
    {
        AddProduct("PR001");

        var id = AddProduct("PR002", "Mouse");

        Assert.Throws<InvalidOperationException>(
            () => _service.Update(
                id,
                Input(
                    sku: "pr001",
                    name: "Changed")));

        var product = _service.GetById(id)!;

        Assert.Equal("PR002", product.SKU);
        Assert.Equal("Mouse", product.Name);
    }

    [Fact]
    public void PRD18_BlockUpdateToInactiveCategory()
    {
        var id = AddProduct();

        var category = _categories.Create(
            new CategoryInput("Inactive Category", null));

        _categories.SetActive(category, false);

        Assert.Throws<InvalidOperationException>(
            () => _service.Update(
                id, Input(categoryId: category)));

        Assert.Equal(
            _categoryId,
            _service.GetById(id)!.CategoryId);
    }

    [Fact]
    public void PRD19_SearchSkuNameAndCategory()
    {
        AddProduct("PR001", "Laptop");
        AddProduct("PR002", "Mouse");

        var category = _categories.Create(
            new CategoryInput("Furniture", null));

        AddProduct("PR003", "Chair", category);

        Assert.Equal(
            "Laptop",
            Assert.Single(
                _service.GetProducts(
                    search: " pr001 ")).Name);

        Assert.Equal(
            "Mouse",
            Assert.Single(
                _service.GetProducts(
                    search: "MOUSE")).Name);

        Assert.Single(
            _service.GetProducts(
                search: "Furniture"));

        Assert.Empty(
            _service.GetProducts(
                search: "Unknown"));
    }

    [Fact]
    public void PRD20_FilterByCategory()
    {
        AddProduct("PR001");

        var category = _categories.Create(
            new CategoryInput("Furniture", null));

        AddProduct("PR002", "Chair", category);

        Assert.Equal(
            "Chair",
            Assert.Single(
                _service.GetProducts(
                    categoryId: category)).Name);

        Assert.Single(
            _service.GetProducts(
                categoryId: _categoryId));

        Assert.Empty(
            _service.GetProducts(
                categoryId: long.MaxValue));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.GetProducts(
                categoryId: 0));
    }

    [Fact]
    public void PRD21_FilterActiveAndInactiveProducts()
    {
        AddProduct("PR001");

        var id = AddProduct("PR002", "Mouse");

        _service.SetActive(id, false);

        Assert.Single(_service.GetProducts());

        Assert.Equal(
            2, _service.GetProducts(true).Count);

        Assert.Empty(
            _service.GetProducts(
                search: "Mouse"));

        Assert.Single(
            _service.GetProducts(
                true, "Mouse"));
    }

    [Fact]
    public void PRD22_CalculateStockBalance()
    {
        var id = AddProduct();

        AddMovement(id, "IN", 100);
        AddMovement(id, "OUT", 30);
        AddMovement(id, "IN", 20);
        AddMovement(id, "OUT", 10);

        var product = _service.GetById(id)!;

        Assert.Equal(80L, product.StockUnits);

        Assert.Equal(
            80L,
            Assert.Single(
                _service.GetProducts()).StockUnits);

        Assert.False(product.IsLowStock);
    }

    [Fact]
    public void PRD23_LowStockThresholdAndFiltering()
    {
        var first = AddProduct(
            "PR001", "Laptop", reorder: 10);

        var second = AddProduct(
            "PR002", "Mouse", reorder: 10);

        var third = AddProduct(
            "PR003", "Keyboard", reorder: 5);

        AddMovement(first, "IN", 50);
        AddMovement(second, "IN", 10);

        var low = _service.GetProducts(
            lowStockOnly: true);

        Assert.Equal(2, low.Count);

        Assert.Contains(
            low, p => p.Id == second);

        Assert.Contains(
            low, p => p.Id == third);

        Assert.DoesNotContain(
            low, p => p.Id == first);

        Assert.All(
            low, p => Assert.True(p.IsLowStock));
    }

    [Fact]
    public void PRD24_DeactivateZeroStockProduct()
    {
        var id = AddProduct();

        AddMovement(id, "IN", 20);
        AddMovement(id, "OUT", 20);

        _service.SetActive(id, false);

        var product = _service.GetById(id)!;

        Assert.False(product.IsActive);
        Assert.False(product.IsLowStock);
        Assert.Equal(0L, product.StockUnits);
        Assert.Empty(_service.GetProducts());
        Assert.Single(_service.GetProducts(true));

        Assert.Empty(
            _service.GetProducts(
                includeInactive: true,
                lowStockOnly: true));

        using var connection =
            _factory.OpenConnection();

        using var command =
            connection.CreateCommand();

        command.CommandText = """
            SELECT COUNT(*)
            FROM StockMovements
            WHERE ProductId = $id;
            """;

        command.Parameters.AddWithValue("$id", id);

        Assert.Equal(
            2L,
            Convert.ToInt64(command.ExecuteScalar()));
    }

    [Fact]
    public void PRD25_BlockPositiveStockDeactivation()
    {
        var id = AddProduct();

        AddMovement(id, "IN", 50);

        Assert.Throws<InvalidOperationException>(
            () => _service.SetActive(id, false));

        Assert.True(
            _service.GetById(id)!.IsActive);

        Assert.Equal(
            50L, _service.GetById(id)!.StockUnits);
    }

    [Fact]
    public void PRD26_BlockNegativeStockDeactivation()
    {
        var id = AddProduct();

        AddMovement(id, "OUT", 5);

        Assert.Throws<InvalidOperationException>(
            () => _service.SetActive(id, false));

        Assert.True(
            _service.GetById(id)!.IsActive);

        Assert.Equal(
            -5L, _service.GetById(id)!.StockUnits);
    }

    [Fact]
    public void PRD27_ReactivateProduct()
    {
        var id = AddProduct();

        _service.SetActive(id, false);
        _service.SetActive(id, true);

        Assert.True(
            _service.GetById(id)!.IsActive);

        Assert.Single(_service.GetProducts());
    }

    [Fact]
    public void PRD28_BlockReactivationInInactiveCategory()
    {
        var id = AddProduct();

        _service.SetActive(id, false);
        _categories.SetActive(_categoryId, false);

        Assert.Throws<InvalidOperationException>(
            () => _service.SetActive(id, true));

        Assert.False(
            _service.GetById(id)!.IsActive);

        _service.Update(
            id,
            Input(name: "Archived Laptop"));

        Assert.Equal(
            "Archived Laptop",
            _service.GetById(id)!.Name);

        _categories.SetActive(_categoryId, true);
        _service.SetActive(id, true);

        Assert.True(
            _service.GetById(id)!.IsActive);
    }

    [Fact]
    public void PRD29_BlockUnitChangeWithStockHistory()
    {
        var id = AddProduct();

        AddMovement(id, "IN", 10);
        AddMovement(id, "OUT", 10);

        Assert.Throws<InvalidOperationException>(
            () => _service.Update(
                id, Input(unit: "BOX")));

        Assert.Equal(
            "PCS", _service.GetById(id)!.Unit);

        _service.Update(
            id,
            Input(unit: "pcs", selling: 160000));

        Assert.Equal(
            160000L,
            _service.GetById(id)!.SellingPriceMinor);
    }

    [Fact]
    public void PRD30_ProtectUnitWithPurchaseOrSaleHistory()
    {
        var first = AddProduct("PR001");
        var second = AddProduct("PR002");

        using (var connection =
            _factory.OpenConnection())
        {
            using var command =
                connection.CreateCommand();

            command.CommandText = """
                INSERT INTO Suppliers (Id, Name)
                VALUES (1, 'Test Supplier');

                INSERT INTO Purchases
                    (Id, ReferenceNo, SupplierId, PurchaseDate)
                VALUES
                    (1, 'TEST-PUR-001', 1, '2026-12-26');

                INSERT INTO PurchaseItems
                    (PurchaseId, ProductId, Quantity, UnitCostMinor)
                VALUES
                    (1, $first, 5, 100);

                INSERT INTO Sales
                    (Id, ReferenceNo, SaleDate)
                VALUES
                    (1, 'TEST-SAL-001', '2026-12-26');

                INSERT INTO SaleItems
                    (SaleId, ProductId, Quantity, UnitPriceMinor)
                VALUES
                    (1, $second, 2, 150);
                """;

            command.Parameters.AddWithValue(
                "$first", first);

            command.Parameters.AddWithValue(
                "$second", second);

            command.ExecuteNonQuery();
        }

        Assert.Throws<InvalidOperationException>(
            () => _service.Update(
                first, Input(sku: "PR001", unit: "BOX")));

        Assert.Throws<InvalidOperationException>(
            () => _service.Update(
                second, Input(sku: "PR002", unit: "BOX")));

        Assert.Equal(
            "PCS", _service.GetById(first)!.Unit);

        Assert.Equal(
            "PCS", _service.GetById(second)!.Unit);
    }

    [Fact]
    public void PRD31_RejectInvalidAndMissingProductIds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.GetById(0));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.Update(-1, Input()));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.SetActive(0, false));

        Assert.Throws<KeyNotFoundException>(
            () => _service.Update(
                long.MaxValue, Input()));

        Assert.Throws<KeyNotFoundException>(
            () => _service.SetActive(
                long.MaxValue, false));
    }

    [Fact]
    public void PRD32_SqlInjectionInputTreatedAsData()
    {
        const string name =
            "Test'); DROP TABLE Products; --";

        var id = AddProduct("PR001", name);

        Assert.Equal(
            name, _service.GetById(id)!.Name);

        AddProduct("PR002", "Safe Product");

        Assert.Equal(
            2, _service.GetProducts(true).Count);

        Assert.Empty(
            _service.GetProducts(
                true, "' OR 1=1 --"));
    }

    [Fact]
    public void PRD33_MissingDatabaseIsNotCreated()
    {
        var path = Path.Combine(
            _directory, "missing.db");

        var service = new SqliteProductService(
            new SqliteConnectionFactory(path));

        Assert.Throws<SqliteException>(
            () => service.GetProducts());

        Assert.Throws<SqliteException>(
            () => service.Create(Input()));

        Assert.False(File.Exists(path));
    }

    [Fact]
    public void PRD34_PersistenceIntegrityAndReadOnlyChecksum()
    {
        var id = AddProduct();

        AddMovement(id, "IN", 20);

        ReleaseDatabasePools();

        var before = System.Security.Cryptography
            .SHA256.HashData(
                File.ReadAllBytes(_databasePath));

        var reopened = new SqliteProductService(
            new SqliteConnectionFactory(_databasePath));

        Assert.Equal(
            20L, reopened.GetById(id)!.StockUnits);

        Assert.Single(reopened.GetProducts());

        ReleaseDatabasePools();

        var after = System.Security.Cryptography
            .SHA256.HashData(
                File.ReadAllBytes(_databasePath));

        Assert.Equal(before, after);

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
    public void PRD35_DashboardReconciliation()
    {
        var first = AddProduct(
            "PR001", "Laptop", reorder: 10);

        var second = AddProduct(
            "PR002", "Mouse", reorder: 10);

        var third = AddProduct(
            "PR003", "Keyboard", reorder: 5);

        AddMovement(first, "IN", 100);
        AddMovement(first, "OUT", 20);
        AddMovement(second, "IN", 5);

        _service.SetActive(third, false);

        Assert.Throws<InvalidOperationException>(
            () => AddProduct("pr003"));

        var products = _service.GetProducts();

        var dashboard = new SqliteDashboardService(
            _factory).GetSummary();

        Assert.Equal(
            (long)products.Count,
            dashboard.TotalProducts);

        Assert.Equal(
            products.Sum(p => p.StockUnits),
            dashboard.StockUnits);

        Assert.Equal(
            (long)products.Count(p => p.IsLowStock),
            dashboard.LowStockProducts);

        Assert.Equal(2L, dashboard.TotalProducts);
        Assert.Equal(85L, dashboard.StockUnits);
        Assert.Equal(1L, dashboard.LowStockProducts);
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
