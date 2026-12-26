using Microsoft.Data.Sqlite;
using SIMS.Application.Inventory;
using SIMS.Domain.Inventory;
using SIMS.Infrastructure.Data;

namespace SIMS.Infrastructure.Inventory;

public sealed class SqliteSupplierService : ISupplierService
{
    private readonly SqliteConnectionFactory _factory;

    public SqliteSupplierService(
        SqliteConnectionFactory factory)
    {
        _factory = factory ??
            throw new ArgumentNullException(nameof(factory));
    }

    private SqliteConnection OpenConnection(bool readOnly)
    {
        var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = _factory.DatabasePath,
                Mode = readOnly
                    ? SqliteOpenMode.ReadOnly
                    : SqliteOpenMode.ReadWrite,
                ForeignKeys = true,
                DefaultTimeout = 30
            }.ToString());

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

    public IReadOnlyList<Supplier> GetSuppliers(
        bool includeInactive = false,
        string? search = null)
    {
        using var connection = OpenConnection(true);
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Id, Name, Phone, Email,
                   Address, IsActive
            FROM Suppliers
            WHERE ($includeInactive = 1 OR IsActive = 1)
              AND (
                  $search = ''
                  OR instr(lower(Name), lower($search)) > 0
                  OR instr(lower(COALESCE(Phone, '')),
                           lower($search)) > 0
                  OR instr(lower(COALESCE(Email, '')),
                           lower($search)) > 0
                  OR instr(lower(COALESCE(Address, '')),
                           lower($search)) > 0
              )
            ORDER BY Name COLLATE NOCASE, Id;
            """;

        command.Parameters.AddWithValue(
            "$includeInactive", includeInactive ? 1 : 0);

        command.Parameters.AddWithValue(
            "$search", search?.Trim() ?? string.Empty);

        using var reader = command.ExecuteReader();

        var suppliers = new List<Supplier>();

        while (reader.Read())
            suppliers.Add(ReadSupplier(reader));

        return suppliers.AsReadOnly();
    }

    public Supplier? GetById(long supplierId)
    {
        SupplierValidator.ValidateId(supplierId);

        using var connection = OpenConnection(true);
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Id, Name, Phone, Email,
                   Address, IsActive
            FROM Suppliers
            WHERE Id = $id;
            """;

        command.Parameters.AddWithValue("$id", supplierId);

        using var reader = command.ExecuteReader();

        return reader.Read()
            ? ReadSupplier(reader)
            : null;
    }

    public long Create(SupplierInput input)
    {
        var normalized =
            SupplierValidator.NormalizeAndValidate(input);

        using var connection = OpenConnection(false);
        using var transaction =
            connection.BeginTransaction(deferred: false);

        using var command = connection.CreateCommand();

        command.Transaction = transaction;

        command.CommandText = """
            INSERT INTO Suppliers
                (Name, Phone, Email, Address, IsActive)
            VALUES
                ($name, $phone, $email, $address, 1)
            RETURNING Id;
            """;

        AddInputParameters(command, normalized);

        var id = Convert.ToInt64(
            command.ExecuteScalar());

        if (id <= 0)
        {
            throw new InvalidOperationException(
                "Supplier creation failed.");
        }

        transaction.Commit();

        return id;
    }

    public void Update(
        long supplierId,
        SupplierInput input)
    {
        SupplierValidator.ValidateId(supplierId);

        var normalized =
            SupplierValidator.NormalizeAndValidate(input);

        using var connection = OpenConnection(false);
        using var transaction =
            connection.BeginTransaction(deferred: false);

        using var command = connection.CreateCommand();

        command.Transaction = transaction;

        command.CommandText = """
            UPDATE Suppliers
            SET Name = $name,
                Phone = $phone,
                Email = $email,
                Address = $address
            WHERE Id = $id;
            """;

        AddInputParameters(command, normalized);

        command.Parameters.AddWithValue("$id", supplierId);

        if (command.ExecuteNonQuery() != 1)
        {
            throw new KeyNotFoundException(
                "Supplier not found.");
        }

        transaction.Commit();
    }

    public void SetActive(
        long supplierId,
        bool isActive)
    {
        SupplierValidator.ValidateId(supplierId);

        using var connection = OpenConnection(false);
        using var transaction =
            connection.BeginTransaction(deferred: false);

        using var command = connection.CreateCommand();

        command.Transaction = transaction;

        command.CommandText = """
            UPDATE Suppliers
            SET IsActive = $active
            WHERE Id = $id;
            """;

        command.Parameters.AddWithValue(
            "$active", isActive ? 1 : 0);

        command.Parameters.AddWithValue(
            "$id", supplierId);

        if (command.ExecuteNonQuery() != 1)
        {
            throw new KeyNotFoundException(
                "Supplier not found.");
        }

        transaction.Commit();
    }

    private static void AddInputParameters(
        SqliteCommand command,
        SupplierInput input)
    {
        command.Parameters.AddWithValue(
            "$name", input.Name);

        command.Parameters.AddWithValue(
            "$phone", (object?)input.Phone ?? DBNull.Value);

        command.Parameters.AddWithValue(
            "$email", (object?)input.Email ?? DBNull.Value);

        command.Parameters.AddWithValue(
            "$address", (object?)input.Address ?? DBNull.Value);
    }

    private static Supplier ReadSupplier(
        SqliteDataReader reader)
    {
        return new Supplier(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.IsDBNull(2)
                ? null : reader.GetString(2),
            reader.IsDBNull(3)
                ? null : reader.GetString(3),
            reader.IsDBNull(4)
                ? null : reader.GetString(4),
            reader.GetInt64(5) == 1);
    }
}
