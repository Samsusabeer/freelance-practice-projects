using System.Globalization;
using Microsoft.Data.Sqlite;
using SIMS.Application.Dashboard;
using SIMS.Infrastructure.Data;

namespace SIMS.Infrastructure.Dashboard;

public sealed class SqliteMonthlyStockService
    : IMonthlyStockService
{
    private readonly SqliteConnectionFactory _factory;

    public SqliteMonthlyStockService(
        SqliteConnectionFactory factory)
    {
        _factory = factory
            ?? throw new ArgumentNullException(nameof(factory));
    }

    public IReadOnlyList<MonthlyStockMovement>
        GetMonthlyMovements(
            DateOnly referenceDate,
            int months = 6)
    {
        if (months < 1 || months > 24)
        {
            throw new ArgumentOutOfRangeException(
                nameof(months));
        }

        var currentMonth = new DateOnly(
            referenceDate.Year,
            referenceDate.Month,
            1);

        var firstMonth =
            currentMonth.AddMonths(-(months - 1));

        var endExclusive =
            currentMonth.AddMonths(1);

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
            SELECT
                strftime(
                    '%Y-%m', CreatedAt, 'localtime'
                ) AS MonthKey,
                COALESCE(SUM(
                    CASE
                        WHEN MovementType = 'IN'
                        THEN Quantity
                        ELSE 0
                    END
                ), 0) AS StockIn,
                COALESCE(SUM(
                    CASE
                        WHEN MovementType = 'OUT'
                        THEN Quantity
                        ELSE 0
                    END
                ), 0) AS StockOut
            FROM StockMovements
            WHERE datetime(CreatedAt, 'localtime') >= $start
              AND datetime(CreatedAt, 'localtime') < $end
            GROUP BY MonthKey
            ORDER BY MonthKey;
            """;

        command.Parameters.AddWithValue(
            "$start",
            firstMonth.ToString(
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture)
                + " 00:00:00");

        command.Parameters.AddWithValue(
            "$end",
            endExclusive.ToString(
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture)
                + " 00:00:00");

        var totals =
            new Dictionary<string, (long In, long Out)>();

        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                totals[reader.GetString(0)] =
                    (reader.GetInt64(1),
                     reader.GetInt64(2));
            }
        }

        var result =
            new List<MonthlyStockMovement>(months);

        for (var i = 0; i < months; i++)
        {
            var month = firstMonth.AddMonths(i);

            var key = month.ToString(
                "yyyy-MM",
                CultureInfo.InvariantCulture);

            totals.TryGetValue(key, out var movement);

            result.Add(
                new MonthlyStockMovement(
                    month,
                    movement.In,
                    movement.Out));
        }

        return result.AsReadOnly();
    }
}
