using Microsoft.Data.Sqlite;
using SIMS.Infrastructure.Data;
using SIMS.Infrastructure.Inventory;

// Only creates a NEW demo database. Never accepts an existing file.
if(args.Length!=1) throw new ArgumentException("Provide a new demo database path.");
string path=Path.GetFullPath(args[0]);
if(File.Exists(path)) throw new IOException("Refusing to modify an existing database.");
if(!Path.GetFileName(path).Equals("sims.db",StringComparison.OrdinalIgnoreCase))
    throw new ArgumentException("Expected a new sims.db.");
var factory=new SqliteConnectionFactory(path);
new DatabaseInitializer(factory).Initialize();
using(var c=factory.OpenConnection())
{
    using var cmd=c.CreateCommand();
    cmd.CommandText="""
        INSERT INTO Categories(Id,Name,Description) VALUES
        (1,'Electronics','Monitors and display equipment'),(2,'Accessories','Computer peripherals'),
        (3,'Furniture','Office furniture'),(4,'Stationery','Office essentials');
        INSERT INTO Suppliers(Id,Name,Phone,Email) VALUES
        (1,'Alpha Electronics LLC','555-0101','alpha@example.com'),
        (2,'Beta Trading','555-0102','beta@example.com'),
        (3,'Office Essentials','555-0103','office@example.com');
        INSERT INTO Products(Id,SKU,Name,CategoryId,Unit,CostPriceMinor,SellingPriceMinor,ReorderLevel) VALUES
        (1,'ELE-001','LED Monitor 24 Inch',1,'PCS',32000,45000,10),
        (2,'ELE-002','USB-C Docking Station',1,'PCS',18000,26000,12),
        (3,'ACC-001','Wireless Mouse',2,'PCS',2400,4500,25),
        (4,'ACC-002','Mechanical Keyboard',2,'PCS',6500,11000,20),
        (5,'FUR-001','Office Chair',3,'PCS',23000,35000,10),
        (6,'STA-001','A4 Paper Ream',4,'PCS',1200,1900,40);
        """;
    cmd.ExecuteNonQuery(); SqliteConnection.ClearPool(c);
}
var service=new SqliteInventoryOperations(factory);
var now=DateOnly.FromDateTime(DateTime.Today);
long[] cost=[32000,18000,2400,6500,23000,1200], price=[45000,26000,4500,11000,35000,1900];
long[] inbound=[60,35,160,85,35,240], outbound=[18,24,60,30,29,82];
for(int month=2;month>=0;month--)
{
    var date=now.AddMonths(-month);
    for(int n=0;n<6;n++)
    {
        long buy=inbound[n]/3+(month==0?inbound[n]%3:0);
        long sell=outbound[n]/3+(month==0?outbound[n]%3:0);
        service.PostPurchase(n<2?1:n<4?2:3,n+1,buy,cost[n],date);
        service.PostSale("Demo Customer",n+1,sell,price[n],date);
    }
}
// With explicitly synthetic demo records, align chart timestamps to the demo business dates.
using(var c=factory.OpenConnection())
{
    using var cmd=c.CreateCommand();
    cmd.CommandText="""
        UPDATE StockMovements SET CreatedAt=COALESCE(
            (SELECT h.PurchaseDate FROM PurchaseItems i JOIN Purchases h ON h.Id=i.PurchaseId WHERE i.Id=StockMovements.PurchaseItemId),
            (SELECT h.SaleDate FROM SaleItems i JOIN Sales h ON h.Id=i.SaleId WHERE i.Id=StockMovements.SaleItemId)
        ) || ' 12:00:00';
        UPDATE Purchases SET CreatedAt=PurchaseDate || ' 12:00:00';
        UPDATE Sales SET CreatedAt=SaleDate || ' 12:00:00';
        """;
    cmd.ExecuteNonQuery();
    cmd.CommandText="PRAGMA integrity_check";
    if((string?)cmd.ExecuteScalar()!="ok") throw new InvalidOperationException("Demo database integrity failed.");
    cmd.CommandText="SELECT COUNT(*) FROM pragma_foreign_key_check";
    if(Convert.ToInt64(cmd.ExecuteScalar())!=0) throw new InvalidOperationException("Demo foreign key check failed.");
    SqliteConnection.ClearPool(c);
}
var products=service.Products(); var purchases=service.Entries(true); var sales=service.Entries(false);
var movements=service.Movements(); var alerts=service.Report(true);
if(products.Count!=6 || purchases.Count!=18 || sales.Count!=18 || movements.Count!=36 ||
    products.Sum(p=>p.Stock)!=372 || alerts.Count!=2 || service.Suppliers().Count!=3)
    throw new InvalidOperationException("Demo reconciliation failed.");
Console.WriteLine($"DEMO VERIFIED: {products.Count} products, {products.Sum(p=>p.Stock)} stock units, {alerts.Count} alerts, 3 suppliers");
Console.WriteLine($"PURCHASES: {purchases.Count}, SALES: {sales.Count}, MOVEMENTS: {movements.Count}");
Console.WriteLine(path);
