using Microsoft.Data.Sqlite;
using SIMS.Application.Dashboard;
using SIMS.Infrastructure.Data;

namespace SIMS.Infrastructure.Dashboard;

public sealed class SqliteDashboardService : IDashboardService
{
    private readonly SqliteConnectionFactory _factory;

    public SqliteDashboardService(SqliteConnectionFactory factory)
    {
        _factory = factory
            ?? throw new ArgumentNullException(nameof(factory));
    }

    public DashboardSummary GetSummary()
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
                    p.ReorderLevel,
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
                GROUP BY p.Id, p.ReorderLevel
            )
            SELECT
                (SELECT COUNT(*) FROM ProductStock),
                (SELECT COALESCE(SUM(StockBalance), 0)
                    FROM ProductStock),
                (SELECT COUNT(*) FROM ProductStock
                    WHERE StockBalance <= ReorderLevel),
                (SELECT COUNT(*) FROM Suppliers
                    WHERE IsActive = 1);
            """;

        using var reader = command.ExecuteReader();

        if (!reader.Read())
        {
            throw new InvalidOperationException(
                "Dashboard summary could not be loaded.");
        }

        return new DashboardSummary(
            reader.GetInt64(0),
            reader.GetInt64(1),
            reader.GetInt64(2),
            reader.GetInt64(3));
    }
}
