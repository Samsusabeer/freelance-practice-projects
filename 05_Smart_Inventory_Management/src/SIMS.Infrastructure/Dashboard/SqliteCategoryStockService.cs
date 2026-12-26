using Microsoft.Data.Sqlite;
using SIMS.Application.Dashboard;
using SIMS.Infrastructure.Data;

namespace SIMS.Infrastructure.Dashboard;

public sealed class SqliteCategoryStockService
    : ICategoryStockService
{
    private readonly SqliteConnectionFactory _factory;

    public SqliteCategoryStockService(
        SqliteConnectionFactory factory)
    {
        _factory = factory
            ?? throw new ArgumentNullException(nameof(factory));
    }

    public IReadOnlyList<CategoryStock> GetCategoryStock()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = _factory.DatabasePath,
            Mode = SqliteOpenMode.ReadOnly,
            ForeignKeys = true,
            DefaultTimeout = 30
        };

        using var connection =
            new SqliteConnection(builder.ToString());

        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = """
            WITH ProductStock AS
            (
                SELECT
                    p.Id,
                    p.CategoryId,
                    COALESCE(
                        SUM(
                            CASE
                                WHEN sm.MovementType = 'IN'
                                    THEN sm.Quantity
                                WHEN sm.MovementType = 'OUT'
                                    THEN -sm.Quantity
                                ELSE 0
                            END
                        ), 0
                    ) AS StockBalance
                FROM Products p
                LEFT JOIN StockMovements sm
                    ON sm.ProductId = p.Id
                WHERE p.IsActive = 1
                GROUP BY p.Id, p.CategoryId
            )
            SELECT
                c.Id,
                c.Name,
                COUNT(ps.Id) AS ProductCount,
                COALESCE(
                    SUM(ps.StockBalance), 0
                ) AS StockUnits
            FROM Categories c
            INNER JOIN ProductStock ps
                ON ps.CategoryId = c.Id
            GROUP BY c.Id, c.Name
            ORDER BY
                StockUnits DESC,
                c.Name COLLATE NOCASE,
                c.Id;
            """;

        var result = new List<CategoryStock>();

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            result.Add(
                new CategoryStock(
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetInt64(2),
                    reader.GetInt64(3)));
        }

        return result.AsReadOnly();
    }
}
