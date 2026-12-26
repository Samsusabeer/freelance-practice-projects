using System.Globalization;
using Microsoft.Data.Sqlite;
using SIMS.Application.Dashboard;
using SIMS.Infrastructure.Data;

namespace SIMS.Infrastructure.Dashboard;

public sealed class SqliteRecentTransactionService
    : IRecentTransactionService
{
    private readonly SqliteConnectionFactory _factory;

    public SqliteRecentTransactionService(
        SqliteConnectionFactory factory)
    {
        _factory = factory
            ?? throw new ArgumentNullException(
                nameof(factory));
    }

    public IReadOnlyList<RecentTransaction>
        GetRecentTransactions(int limit = 5)
    {
        if (limit < 1 || limit > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(limit),
                "Limit must be between 1 and 100.");
        }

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
            WITH Transactions AS
            (
                SELECT
                    p.Id AS TransactionId,
                    p.ReferenceNo,
                    'Purchase' AS TransactionType,
                    p.PurchaseDate AS TransactionDate,
                    p.CreatedAt,
                    SUM(pi.Quantity) AS Quantity
                FROM Purchases p
                INNER JOIN PurchaseItems pi
                    ON pi.PurchaseId = p.Id
                GROUP BY
                    p.Id,
                    p.ReferenceNo,
                    p.PurchaseDate,
                    p.CreatedAt

                UNION ALL

                SELECT
                    s.Id AS TransactionId,
                    s.ReferenceNo,
                    'Sale' AS TransactionType,
                    s.SaleDate AS TransactionDate,
                    s.CreatedAt,
                    SUM(si.Quantity) AS Quantity
                FROM Sales s
                INNER JOIN SaleItems si
                    ON si.SaleId = s.Id
                GROUP BY
                    s.Id,
                    s.ReferenceNo,
                    s.SaleDate,
                    s.CreatedAt
            )
            SELECT
                TransactionId,
                ReferenceNo,
                TransactionType,
                TransactionDate,
                Quantity
            FROM Transactions
            ORDER BY
                TransactionDate DESC,
                CreatedAt DESC,
                TransactionType ASC,
                TransactionId DESC
            LIMIT $limit;
            """;

        command.Parameters.AddWithValue(
            "$limit", limit);

        var result =
            new List<RecentTransaction>();

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            var transactionDate = DateOnly.ParseExact(
                reader.GetString(3),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture);

            result.Add(
                new RecentTransaction(
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    transactionDate,
                    reader.GetInt64(4)));
        }

        return result.AsReadOnly();
    }
}
