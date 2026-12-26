namespace SIMS.Infrastructure.Data;

public sealed class DatabaseInitializer
{
    private readonly SqliteConnectionFactory _factory;

    public DatabaseInitializer(SqliteConnectionFactory factory)
    {
        _factory = factory;
    }

    public void Initialize()
    {
        using var connection = _factory.OpenConnection();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();

        command.Transaction = transaction;

        command.CommandText = """
            CREATE TABLE IF NOT EXISTS SchemaVersions (
                Version INTEGER PRIMARY KEY,
                AppliedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
            );
            """;

        command.ExecuteNonQuery();

        command.CommandText =
            "SELECT COALESCE(MAX(Version), 0) FROM SchemaVersions;";

        var version = Convert.ToInt32(command.ExecuteScalar());

        if (version > 1)
            throw new InvalidOperationException(
                "Database version is newer than this application.");

        if (version == 1)
        {
            transaction.Commit();
            return;
        }

        command.CommandText = """
            CREATE TABLE Categories (
                Id INTEGER PRIMARY KEY,
                Name TEXT NOT NULL COLLATE NOCASE UNIQUE,
                Description TEXT,
                IsActive INTEGER NOT NULL DEFAULT 1
                    CHECK (IsActive IN (0, 1))
            );

            CREATE TABLE Products (
                Id INTEGER PRIMARY KEY,
                SKU TEXT NOT NULL COLLATE NOCASE UNIQUE,
                Name TEXT NOT NULL,
                CategoryId INTEGER NOT NULL,
                Unit TEXT NOT NULL DEFAULT 'PCS',
                CostPriceMinor INTEGER NOT NULL DEFAULT 0
                    CHECK (CostPriceMinor >= 0),
                SellingPriceMinor INTEGER NOT NULL DEFAULT 0
                    CHECK (SellingPriceMinor >= 0),
                ReorderLevel INTEGER NOT NULL DEFAULT 0
                    CHECK (ReorderLevel >= 0),
                IsActive INTEGER NOT NULL DEFAULT 1
                    CHECK (IsActive IN (0, 1)),
                FOREIGN KEY (CategoryId) REFERENCES Categories(Id)
            );

            CREATE TABLE Suppliers (
                Id INTEGER PRIMARY KEY,
                Name TEXT NOT NULL,
                Phone TEXT,
                Email TEXT,
                Address TEXT,
                IsActive INTEGER NOT NULL DEFAULT 1
                    CHECK (IsActive IN (0, 1))
            );

            CREATE TABLE Purchases (
                Id INTEGER PRIMARY KEY,
                ReferenceNo TEXT NOT NULL UNIQUE,
                SupplierId INTEGER NOT NULL,
                PurchaseDate TEXT NOT NULL,
                Notes TEXT,
                CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                FOREIGN KEY (SupplierId) REFERENCES Suppliers(Id)
            );

            CREATE TABLE PurchaseItems (
                Id INTEGER PRIMARY KEY,
                PurchaseId INTEGER NOT NULL,
                ProductId INTEGER NOT NULL,
                Quantity INTEGER NOT NULL CHECK (Quantity > 0),
                UnitCostMinor INTEGER NOT NULL
                    CHECK (UnitCostMinor >= 0),
                FOREIGN KEY (PurchaseId) REFERENCES Purchases(Id),
                FOREIGN KEY (ProductId) REFERENCES Products(Id)
            );

            CREATE TABLE Sales (
                Id INTEGER PRIMARY KEY,
                ReferenceNo TEXT NOT NULL UNIQUE,
                CustomerName TEXT,
                SaleDate TEXT NOT NULL,
                Notes TEXT,
                CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE SaleItems (
                Id INTEGER PRIMARY KEY,
                SaleId INTEGER NOT NULL,
                ProductId INTEGER NOT NULL,
                Quantity INTEGER NOT NULL CHECK (Quantity > 0),
                UnitPriceMinor INTEGER NOT NULL
                    CHECK (UnitPriceMinor >= 0),
                FOREIGN KEY (SaleId) REFERENCES Sales(Id),
                FOREIGN KEY (ProductId) REFERENCES Products(Id)
            );

            CREATE TABLE StockMovements (
                Id INTEGER PRIMARY KEY,
                ProductId INTEGER NOT NULL,
                MovementType TEXT NOT NULL
                    CHECK (MovementType IN ('IN', 'OUT')),
                Quantity INTEGER NOT NULL CHECK (Quantity > 0),
                PurchaseItemId INTEGER UNIQUE,
                SaleItemId INTEGER UNIQUE,
                Notes TEXT,
                CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                CHECK (
                    (MovementType = 'IN' AND
                     SaleItemId IS NULL)
                    OR
                    (MovementType = 'OUT' AND
                     PurchaseItemId IS NULL)
                ),
                FOREIGN KEY (ProductId) REFERENCES Products(Id),
                FOREIGN KEY (PurchaseItemId) REFERENCES PurchaseItems(Id),
                FOREIGN KEY (SaleItemId) REFERENCES SaleItems(Id)
            );

            CREATE TABLE Users (
                Id INTEGER PRIMARY KEY,
                Username TEXT NOT NULL COLLATE NOCASE UNIQUE,
                PasswordHash TEXT NOT NULL,
                Role TEXT NOT NULL
                    CHECK (Role IN ('Admin', 'Staff')),
                IsActive INTEGER NOT NULL DEFAULT 1
                    CHECK (IsActive IN (0, 1))
            );

            CREATE TABLE AuditLogs (
                Id INTEGER PRIMARY KEY,
                UserId INTEGER,
                Action TEXT NOT NULL,
                Details TEXT,
                CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                FOREIGN KEY (UserId) REFERENCES Users(Id)
            );

            CREATE TABLE Settings (
                Key TEXT PRIMARY KEY NOT NULL,
                Value TEXT NOT NULL
            );

            CREATE INDEX IX_Products_CategoryId
                ON Products(CategoryId);

            CREATE INDEX IX_Purchases_SupplierId
                ON Purchases(SupplierId);

            CREATE INDEX IX_PurchaseItems_PurchaseId
                ON PurchaseItems(PurchaseId);

            CREATE INDEX IX_SaleItems_SaleId
                ON SaleItems(SaleId);

            CREATE INDEX IX_StockMovements_ProductId
                ON StockMovements(ProductId);

            INSERT INTO SchemaVersions (Version) VALUES (1);
            """;

        command.ExecuteNonQuery();
        transaction.Commit();
    }
}
