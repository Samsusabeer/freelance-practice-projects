using Microsoft.Data.Sqlite;
using SIMS.Application.Inventory;
using SIMS.Domain.Inventory;
using SIMS.Infrastructure.Data;

namespace SIMS.Infrastructure.Inventory;

public sealed class SqliteCategoryService : ICategoryService
{
    private readonly SqliteConnectionFactory _factory;

    public SqliteCategoryService(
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

    public IReadOnlyList<Category> GetCategories(
        bool includeInactive = false,
        string? search = null)
    {
        using var connection = OpenConnection(true);
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Id, Name, Description, IsActive
            FROM Categories
            WHERE ($includeInactive = 1 OR IsActive = 1)
              AND (
                  $search = ''
                  OR instr(lower(Name), lower($search)) > 0
                  OR instr(
                      lower(COALESCE(Description, '')),
                      lower($search)
                  ) > 0
              )
            ORDER BY Name COLLATE NOCASE, Id;
            """;

        command.Parameters.AddWithValue(
            "$includeInactive",
            includeInactive ? 1 : 0);

        command.Parameters.AddWithValue(
            "$search",
            search?.Trim() ?? string.Empty);

        var categories = new List<Category>();

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            categories.Add(ReadCategory(reader));
        }

        return categories.AsReadOnly();
    }

    public Category? GetById(long categoryId)
    {
        CategoryValidator.ValidateId(categoryId);

        using var connection = OpenConnection(true);
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Id, Name, Description, IsActive
            FROM Categories
            WHERE Id = $id;
            """;

        command.Parameters.AddWithValue(
            "$id", categoryId);

        using var reader = command.ExecuteReader();

        return reader.Read()
            ? ReadCategory(reader)
            : null;
    }

    public long Create(CategoryInput input)
    {
        var validated =
            CategoryValidator.NormalizeAndValidate(input);

        using var connection = OpenConnection(false);
        using var transaction =
            connection.BeginTransaction(deferred: false);

        try
        {
            using var command = connection.CreateCommand();

            command.Transaction = transaction;

            command.CommandText = """
                INSERT INTO Categories
                    (Name, Description, IsActive)
                VALUES
                    ($name, $description, 1)
                RETURNING Id;
                """;

            AddInputParameters(command, validated);

            var result = command.ExecuteScalar();

            if (result is not long categoryId ||
                categoryId <= 0)
            {
                throw new InvalidOperationException(
                    "Category creation did not return an ID.");
            }

            transaction.Commit();

            return categoryId;
        }
        catch (SqliteException ex)
            when (ex.SqliteExtendedErrorCode == 2067)
        {
            throw new InvalidOperationException(
                "A category with this name already exists.",
                ex);
        }
    }

    public void Update(
        long categoryId,
        CategoryInput input)
    {
        CategoryValidator.ValidateId(categoryId);

        var validated =
            CategoryValidator.NormalizeAndValidate(input);

        using var connection = OpenConnection(false);
        using var transaction =
            connection.BeginTransaction(deferred: false);

        try
        {
            using var command = connection.CreateCommand();

            command.Transaction = transaction;

            command.CommandText = """
                UPDATE Categories
                SET Name = $name,
                    Description = $description
                WHERE Id = $id;
                """;

            AddInputParameters(command, validated);

            command.Parameters.AddWithValue(
                "$id", categoryId);

            if (command.ExecuteNonQuery() != 1)
            {
                throw new KeyNotFoundException(
                    "Category was not found.");
            }

            transaction.Commit();
        }
        catch (SqliteException ex)
            when (ex.SqliteExtendedErrorCode == 2067)
        {
            throw new InvalidOperationException(
                "A category with this name already exists.",
                ex);
        }
    }

    public void SetActive(
        long categoryId,
        bool isActive)
    {
        CategoryValidator.ValidateId(categoryId);

        using var connection = OpenConnection(false);
        using var transaction =
            connection.BeginTransaction(deferred: false);

        using var command = connection.CreateCommand();

        command.Transaction = transaction;

        command.CommandText = """
            SELECT COUNT(*)
            FROM Categories
            WHERE Id = $id;
            """;

        command.Parameters.AddWithValue(
            "$id", categoryId);

        if (Convert.ToInt64(command.ExecuteScalar()) != 1)
        {
            throw new KeyNotFoundException(
                "Category was not found.");
        }

        if (!isActive)
        {
            command.CommandText = """
                SELECT COUNT(*)
                FROM Products
                WHERE CategoryId = $id
                  AND IsActive = 1;
                """;

            var activeProducts =
                Convert.ToInt64(command.ExecuteScalar());

            if (activeProducts > 0)
            {
                throw new InvalidOperationException(
                    "Category cannot be deactivated while " +
                    "it contains active products.");
            }
        }

        command.CommandText = """
            UPDATE Categories
            SET IsActive = $isActive
            WHERE Id = $id;
            """;

        command.Parameters.AddWithValue(
            "$isActive", isActive ? 1 : 0);

        if (command.ExecuteNonQuery() != 1)
        {
            throw new InvalidOperationException(
                "Category status update failed.");
        }

        transaction.Commit();
    }

    private static Category ReadCategory(
        SqliteDataReader reader)
    {
        return new Category(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.IsDBNull(2)
                ? null
                : reader.GetString(2),
            reader.GetInt64(3) == 1);
    }

    private static void AddInputParameters(
        SqliteCommand command,
        CategoryInput input)
    {
        command.Parameters.AddWithValue(
            "$name", input.Name);

        command.Parameters.AddWithValue(
            "$description",
            (object?)input.Description ?? DBNull.Value);
    }
}
