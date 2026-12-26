using SIMS.Infrastructure.Data;

if (args.Length != 1)
{
    Console.Error.WriteLine("A database path is required.");
    return 1;
}

try
{
    var path = Path.GetFullPath(args[0]);

    if (File.Exists(path))
        throw new InvalidOperationException(
            "Database already exists. Initialization stopped.");

    var factory = new SqliteConnectionFactory(path);
    var initializer = new DatabaseInitializer(factory);

    initializer.Initialize();

    using var connection = factory.OpenConnection();
    using var command = connection.CreateCommand();

    object? Scalar(string sql)
    {
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    var tableCount = Convert.ToInt64(Scalar("""
        SELECT COUNT(*) FROM sqlite_master
        WHERE type = 'table'
        AND name NOT LIKE 'sqlite_%';
        """));

    var version = Convert.ToInt64(Scalar(
        "SELECT MAX(Version) FROM SchemaVersions;"));

    var foreignKeys = Convert.ToInt64(Scalar(
        "PRAGMA foreign_keys;"));

    var integrity = Convert.ToString(Scalar(
        "PRAGMA integrity_check;"));

    Console.WriteLine("\n=== DATABASE VERIFICATION ===");
    Console.WriteLine($"Database: {path}");
    Console.WriteLine($"Tables: {tableCount}");
    Console.WriteLine($"Schema version: {version}");
    Console.WriteLine($"Foreign keys: {foreignKeys}");
    Console.WriteLine($"Integrity: {integrity}");

    if (tableCount != 12 ||
        version != 1 ||
        foreignKeys != 1 ||
        integrity != "ok")
    {
        throw new InvalidOperationException(
            "Database verification failed.");
    }

    command.CommandText = "PRAGMA foreign_key_check;";

    using (var reader = command.ExecuteReader())
    {
        if (reader.Read())
            throw new InvalidOperationException(
                "Foreign key integrity check failed.");
    }

    Console.WriteLine("\n=== TABLE RECORD COUNTS ===");

    string[] tables =
    [
        "Categories",
        "Products",
        "Suppliers",
        "Purchases",
        "PurchaseItems",
        "Sales",
        "SaleItems",
        "StockMovements",
        "Users",
        "AuditLogs",
        "Settings",
        "SchemaVersions"
    ];

    foreach (var table in tables)
    {
        var count = Convert.ToInt64(
            Scalar($"SELECT COUNT(*) FROM {table};"));

        Console.WriteLine($"{table}: {count}");

        var expected = table == "SchemaVersions" ? 1 : 0;

        if (count != expected)
            throw new InvalidOperationException(
                $"Unexpected records in {table}.");
    }

    Console.WriteLine("\nDATABASE INITIALIZATION: PASS");
    Console.WriteLine("DATABASE INTEGRITY: PASS");
    Console.WriteLine("EMPTY BUSINESS DATA: PASS");

    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}
