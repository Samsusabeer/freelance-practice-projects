using Microsoft.Data.Sqlite;
using SIMS.Application.Inventory;
using SIMS.Domain.Inventory;
using SIMS.Infrastructure.Data;

namespace SIMS.Infrastructure.Inventory;

public sealed class SqliteProductService : IProductService
{
    private readonly SqliteConnectionFactory _factory;

    public SqliteProductService(
        SqliteConnectionFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
    }

    private SqliteConnection OpenConnection(bool readOnly)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = _factory.DatabasePath,
            Mode = readOnly
                ? SqliteOpenMode.ReadOnly
                : SqliteOpenMode.ReadWrite,
            ForeignKeys = true,
            DefaultTimeout = 30
        };

        var connection = new SqliteConnection(
            builder.ToString());

        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private const string ProductQuery = """
        WITH StockBalances AS
        (
            SELECT
                ProductId,
                SUM(
                    CASE
                        WHEN MovementType = 'IN'
                            THEN Quantity
                        WHEN MovementType = 'OUT'
                            THEN -Quantity
                        ELSE 0
                    END
                ) AS StockUnits
            FROM StockMovements
            GROUP BY ProductId
        )
        SELECT
            p.Id,
            p.SKU,
            p.Name,
            p.CategoryId,
            c.Name AS CategoryName,
            p.Unit,
            p.CostPriceMinor,
            p.SellingPriceMinor,
            p.ReorderLevel,
            COALESCE(sb.StockUnits, 0) AS StockUnits,
            p.IsActive
        FROM Products p
        INNER JOIN Categories c
            ON c.Id = p.CategoryId
        LEFT JOIN StockBalances sb
            ON sb.ProductId = p.Id
        """;

    public IReadOnlyList<Product> GetProducts(
        bool includeInactive = false,
        string? search = null,
        long? categoryId = null,
        bool lowStockOnly = false)
    {
        if (categoryId.HasValue)
        {
            CategoryValidator.ValidateId(
                categoryId.Value);
        }

        using var connection = OpenConnection(true);
        using var command = connection.CreateCommand();

        command.CommandText = ProductQuery + """

            WHERE
                ($includeInactive = 1 OR p.IsActive = 1)
                AND (
                    $categoryId IS NULL
                    OR p.CategoryId = $categoryId
                )
                AND (
                    $search = ''
                    OR instr(
                        lower(p.SKU),
                        lower($search)
                    ) > 0
                    OR instr(
                        lower(p.Name),
                        lower($search)
                    ) > 0
                    OR instr(
                        lower(c.Name),
                        lower($search)
                    ) > 0
                )
                AND (
                    $lowStockOnly = 0
                    OR (
                        p.IsActive = 1
                        AND COALESCE(sb.StockUnits, 0)
                            <= p.ReorderLevel
                    )
                )
            ORDER BY
                p.Name COLLATE NOCASE,
                p.SKU COLLATE NOCASE,
                p.Id;
            """;

        command.Parameters.AddWithValue(
            "$includeInactive",
            includeInactive ? 1 : 0);

        command.Parameters.AddWithValue(
            "$categoryId",
            (object?)categoryId ?? DBNull.Value);

        command.Parameters.AddWithValue(
            "$search",
            search?.Trim() ?? string.Empty);

        command.Parameters.AddWithValue(
            "$lowStockOnly",
            lowStockOnly ? 1 : 0);

        var products = new List<Product>();

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            products.Add(ReadProduct(reader));
        }

        return products.AsReadOnly();
    }

    public Product? GetById(long productId)
    {
        ProductValidator.ValidateId(productId);

        using var connection = OpenConnection(true);
        using var command = connection.CreateCommand();

        command.CommandText = ProductQuery + """

            WHERE p.Id = $id;
            """;

        command.Parameters.AddWithValue(
            "$id", productId);

        using var reader = command.ExecuteReader();

        return reader.Read()
            ? ReadProduct(reader)
            : null;
    }

    public long Create(ProductInput input)
    {
        var validated =
            ProductValidator.NormalizeAndValidate(input);

        using var connection = OpenConnection(false);

        using var transaction =
            connection.BeginTransaction(deferred: false);

        EnsureActiveCategory(
            connection,
            transaction,
            validated.CategoryId);

        try
        {
            using var command =
                connection.CreateCommand();

            command.Transaction = transaction;

            command.CommandText = """
                INSERT INTO Products
                (
                    SKU,
                    Name,
                    CategoryId,
                    Unit,
                    CostPriceMinor,
                    SellingPriceMinor,
                    ReorderLevel,
                    IsActive
                )
                VALUES
                (
                    $sku,
                    $name,
                    $categoryId,
                    $unit,
                    $cost,
                    $selling,
                    $reorder,
                    1
                )
                RETURNING Id;
                """;

            AddInputParameters(command, validated);

            var result = command.ExecuteScalar();

            if (result is not long productId ||
                productId <= 0)
            {
                throw new InvalidOperationException(
                    "Product creation did not return an ID.");
            }

            transaction.Commit();

            return productId;
        }
        catch (SqliteException ex)
            when (ex.SqliteExtendedErrorCode == 2067)
        {
            throw new InvalidOperationException(
                "A product with this SKU already exists.",
                ex);
        }
    }

    public void Update(
        long productId,
        ProductInput input)
    {
        ProductValidator.ValidateId(productId);

        var validated =
            ProductValidator.NormalizeAndValidate(input);

        using var connection = OpenConnection(false);

        using var transaction =
            connection.BeginTransaction(deferred: false);

        var existing = GetProductState(
            connection,
            transaction,
            productId);

        if (existing.IsActive ||
            existing.CategoryId != validated.CategoryId)
        {
            EnsureActiveCategory(
                connection,
                transaction,
                validated.CategoryId);
        }

        if (!string.Equals(
            existing.Unit,
            validated.Unit,
            StringComparison.OrdinalIgnoreCase))
        {
            if (HasTransactionHistory(
                connection,
                transaction,
                productId))
            {
                throw new InvalidOperationException(
                    "Product unit cannot be changed " +
                    "after transaction history exists.");
            }
        }

        try
        {
            using var command =
                connection.CreateCommand();

            command.Transaction = transaction;

            command.CommandText = """
                UPDATE Products
                SET
                    SKU = $sku,
                    Name = $name,
                    CategoryId = $categoryId,
                    Unit = $unit,
                    CostPriceMinor = $cost,
                    SellingPriceMinor = $selling,
                    ReorderLevel = $reorder
                WHERE Id = $id;
                """;

            AddInputParameters(command, validated);

            command.Parameters.AddWithValue(
                "$id", productId);

            if (command.ExecuteNonQuery() != 1)
            {
                throw new InvalidOperationException(
                    "Product update failed.");
            }

            transaction.Commit();
        }
        catch (SqliteException ex)
            when (ex.SqliteExtendedErrorCode == 2067)
        {
            throw new InvalidOperationException(
                "A product with this SKU already exists.",
                ex);
        }
    }

    public void SetActive(
        long productId,
        bool isActive)
    {
        ProductValidator.ValidateId(productId);

        using var connection = OpenConnection(false);

        using var transaction =
            connection.BeginTransaction(deferred: false);

        var existing = GetProductState(
            connection,
            transaction,
            productId);

        if (isActive)
        {
            EnsureActiveCategory(
                connection,
                transaction,
                existing.CategoryId);
        }
        else
        {
            var stock = GetStockBalance(
                connection,
                transaction,
                productId);

            if (stock != 0)
            {
                throw new InvalidOperationException(
                    "Product cannot be deactivated " +
                    "while its stock balance is nonzero.");
            }
        }

        using var command = connection.CreateCommand();

        command.Transaction = transaction;

        command.CommandText = """
            UPDATE Products
            SET IsActive = $active
            WHERE Id = $id;
            """;

        command.Parameters.AddWithValue(
            "$active", isActive ? 1 : 0);

        command.Parameters.AddWithValue(
            "$id", productId);

        if (command.ExecuteNonQuery() != 1)
        {
            throw new InvalidOperationException(
                "Product status update failed.");
        }

        transaction.Commit();
    }

    private static void EnsureActiveCategory(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long categoryId)
    {
        using var command = connection.CreateCommand();

        command.Transaction = transaction;

        command.CommandText = """
            SELECT IsActive
            FROM Categories
            WHERE Id = $id;
            """;

        command.Parameters.AddWithValue(
            "$id", categoryId);

        var result = command.ExecuteScalar();

        if (result is null || result == DBNull.Value)
        {
            throw new KeyNotFoundException(
                "Category was not found.");
        }

        if (Convert.ToInt64(result) != 1)
        {
            throw new InvalidOperationException(
                "Product requires an active category.");
        }
    }

    private sealed record ProductState(
        long CategoryId,
        string Unit,
        bool IsActive);

    private static ProductState GetProductState(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long productId)
    {
        using var command = connection.CreateCommand();

        command.Transaction = transaction;

        command.CommandText = """
            SELECT CategoryId, Unit, IsActive
            FROM Products
            WHERE Id = $id;
            """;

        command.Parameters.AddWithValue(
            "$id", productId);

        using var reader = command.ExecuteReader();

        if (!reader.Read())
        {
            throw new KeyNotFoundException(
                "Product was not found.");
        }

        return new ProductState(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.GetInt64(2) == 1);
    }

    private static bool HasTransactionHistory(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long productId)
    {
        using var command = connection.CreateCommand();

        command.Transaction = transaction;

        command.CommandText = """
            SELECT CASE WHEN
                EXISTS (
                    SELECT 1
                    FROM StockMovements
                    WHERE ProductId = $id
                )
                OR EXISTS (
                    SELECT 1
                    FROM PurchaseItems
                    WHERE ProductId = $id
                )
                OR EXISTS (
                    SELECT 1
                    FROM SaleItems
                    WHERE ProductId = $id
                )
            THEN 1 ELSE 0 END;
            """;

        command.Parameters.AddWithValue(
            "$id", productId);

        return Convert.ToInt64(
            command.ExecuteScalar()) == 1;
    }

    private static long GetStockBalance(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long productId)
    {
        using var command = connection.CreateCommand();

        command.Transaction = transaction;

        command.CommandText = """
            SELECT COALESCE(
                SUM(
                    CASE
                        WHEN MovementType = 'IN'
                            THEN Quantity
                        WHEN MovementType = 'OUT'
                            THEN -Quantity
                        ELSE 0
                    END
                ), 0)
            FROM StockMovements
            WHERE ProductId = $id;
            """;

        command.Parameters.AddWithValue(
            "$id", productId);

        return Convert.ToInt64(
            command.ExecuteScalar());
    }

    private static Product ReadProduct(
        SqliteDataReader reader)
    {
        return new Product(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetInt64(3),
            reader.GetString(4),
            reader.GetString(5),
            reader.GetInt64(6),
            reader.GetInt64(7),
            reader.GetInt64(8),
            reader.GetInt64(9),
            reader.GetInt64(10) == 1);
    }

    private static void AddInputParameters(
        SqliteCommand command,
        ProductInput input)
    {
        command.Parameters.AddWithValue(
            "$sku", input.SKU);

        command.Parameters.AddWithValue(
            "$name", input.Name);

        command.Parameters.AddWithValue(
            "$categoryId", input.CategoryId);

        command.Parameters.AddWithValue(
            "$unit", input.Unit);

        command.Parameters.AddWithValue(
            "$cost", input.CostPriceMinor);

        command.Parameters.AddWithValue(
            "$selling", input.SellingPriceMinor);

        command.Parameters.AddWithValue(
            "$reorder", input.ReorderLevel);
    }
}
