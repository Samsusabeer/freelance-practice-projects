using System.Globalization;
using Microsoft.Data.Sqlite;
using SIMS.Application.Inventory;
using SIMS.Infrastructure.Data;

namespace SIMS.Infrastructure.Inventory;

public sealed class SqliteInventoryOperations(SqliteConnectionFactory factory) : IInventoryOperations
{
    private SqliteConnection Open(bool write = false)
    {
        var cs = new SqliteConnectionStringBuilder
        {
            DataSource = factory.DatabasePath,
            Mode = write ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly,
            ForeignKeys = true, Pooling = false, DefaultTimeout = 30
        };
        var c = new SqliteConnection(cs.ToString());
        try { c.Open(); return c; }
        catch { c.Dispose(); throw; }
    }
    private const string Balance = """
        COALESCE((SELECT SUM(CASE WHEN m.MovementType='IN' THEN m.Quantity
            ELSE -m.Quantity END) FROM StockMovements m WHERE m.ProductId=p.Id),0)
        """;
    private static SqliteCommand Cmd(SqliteConnection c, SqliteTransaction? tx,
        string sql, params (string Name, object? Value)[] parameters)
    {
        var command = c.CreateCommand(); command.Transaction = tx; command.CommandText = sql;
        foreach (var (name,value) in parameters) command.Parameters.AddWithValue(name,value ?? DBNull.Value);
        return command;
    }
    private static long Number(SqliteConnection c, SqliteTransaction? t, string sql,
        params (string Name, object? Value)[] parameters)
    {
        using var cmd = Cmd(c,t,sql,parameters);
        return Convert.ToInt64(cmd.ExecuteScalar(),CultureInfo.InvariantCulture);
    }
    private static void Execute(SqliteConnection c, SqliteTransaction t, string sql,
        params (string Name, object? Value)[] parameters)
    {
        using var cmd = Cmd(c,t,sql,parameters); cmd.ExecuteNonQuery();
    }
    public IReadOnlyList<InventoryProduct> Products()
    {
        using var c = Open();
        using var cmd = Cmd(c,null,$"""
            SELECT p.Id,p.SKU,p.Name,{Balance},p.CostPriceMinor,p.SellingPriceMinor
            FROM Products p JOIN Categories g ON p.CategoryId=g.Id
            WHERE p.IsActive=1 AND g.IsActive=1 ORDER BY p.SKU
            """);
        using var r = cmd.ExecuteReader(); var rows = new List<InventoryProduct>();
        while(r.Read()) rows.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),
            r.GetInt64(3),r.GetInt64(4),r.GetInt64(5)));
        return rows;
    }
    public IReadOnlyList<InventorySupplier> Suppliers()
    {
        using var c = Open(); using var cmd = Cmd(c,null,"SELECT Id,Name FROM Suppliers WHERE IsActive=1 ORDER BY Name,Id");
        using var r = cmd.ExecuteReader(); var rows = new List<InventorySupplier>();
        while(r.Read()) rows.Add(new(r.GetInt64(0),r.GetString(1)));
        return rows;
    }
    public string PostPurchase(long supplierId,long productId,long quantity,long priceMinor,DateOnly date)
        => Post(true,supplierId,null,productId,quantity,priceMinor,date);
    public string PostSale(string? customer,long productId,long quantity,long priceMinor,DateOnly date)
        => Post(false,0,customer,productId,quantity,priceMinor,date);
    private string Post(bool purchase,long supplierId,string? customer,long productId,long qty,long price,DateOnly date)
    {
        if(productId<=0 || qty<=0 || qty>1_000_000) throw new ArgumentException("Select a product and enter quantity from 1 to 1,000,000.");
        if(price<0 || price>1_000_000_000_000L) throw new ArgumentException("Invalid unit price.");
        _ = checked(qty*price);
        if(date>DateOnly.FromDateTime(DateTime.Today) || date.Year<2000) throw new ArgumentException("Select a valid date up to today.");
        customer=customer?.Trim();
        if(customer?.Length>200 || customer?.Any(char.IsControl)==true) throw new ArgumentException("Invalid customer name.");
        using var c=Open(true);
        using var t=c.BeginTransaction(deferred:false);
        if(Number(c,t,"""
            SELECT COUNT(*) FROM Products p JOIN Categories g ON g.Id=p.CategoryId
            WHERE p.Id=$p AND p.IsActive=1 AND g.IsActive=1
            """,("$p",productId))!=1) throw new InvalidOperationException("The product or its category is inactive or missing.");
        if(purchase && Number(c,t,"SELECT COUNT(*) FROM Suppliers WHERE Id=$s AND IsActive=1",("$s",supplierId))!=1)
            throw new InvalidOperationException("Select an active supplier.");
        long stock=Number(c,t,$"SELECT {Balance} FROM Products p WHERE p.Id=$p",("$p",productId));
        if(!purchase && stock<qty) throw new InvalidOperationException($"Insufficient stock. Available: {stock:N0}.");
        _=checked(stock+(purchase?qty:-qty));
        string reference=(purchase?"PUR-":"SAL-")+Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        string day=date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        long header, item;
        if(purchase)
        {
            header=Number(c,t,"INSERT INTO Purchases(ReferenceNo,SupplierId,PurchaseDate) VALUES($r,$s,$d) RETURNING Id",
                ("$r",reference),("$s",supplierId),("$d",day));
            item=Number(c,t,"INSERT INTO PurchaseItems(PurchaseId,ProductId,Quantity,UnitCostMinor) VALUES($h,$p,$q,$v) RETURNING Id",
                ("$h",header),("$p",productId),("$q",qty),("$v",price));
            Execute(c,t,"INSERT INTO StockMovements(ProductId,MovementType,Quantity,PurchaseItemId) VALUES($p,'IN',$q,$i)",
                ("$p",productId),("$q",qty),("$i",item));
        }
        else
        {
            header=Number(c,t,"INSERT INTO Sales(ReferenceNo,CustomerName,SaleDate) VALUES($r,$s,$d) RETURNING Id",
                ("$r",reference),("$s",string.IsNullOrWhiteSpace(customer)?null:customer),("$d",day));
            item=Number(c,t,"INSERT INTO SaleItems(SaleId,ProductId,Quantity,UnitPriceMinor) VALUES($h,$p,$q,$v) RETURNING Id",
                ("$h",header),("$p",productId),("$q",qty),("$v",price));
            Execute(c,t,"INSERT INTO StockMovements(ProductId,MovementType,Quantity,SaleItemId) VALUES($p,'OUT',$q,$i)",
                ("$p",productId),("$q",qty),("$i",item));
        }
        Execute(c,t,"INSERT INTO AuditLogs(Action,Details) VALUES($a,$d)",("$a",purchase?"Purchase posted":"Sale posted"),("$d",reference));
        t.Commit(); return reference;
    }
    public IReadOnlyList<InventoryEntry> Entries(bool purchase)
    {
        using var c=Open();
        using var cmd=Cmd(c,null,purchase?"""
            SELECT h.ReferenceNo,h.PurchaseDate,s.Name,p.SKU,p.Name,i.Quantity,i.UnitCostMinor
            FROM Purchases h JOIN PurchaseItems i ON i.PurchaseId=h.Id
            JOIN Products p ON p.Id=i.ProductId JOIN Suppliers s ON s.Id=h.SupplierId
            ORDER BY h.PurchaseDate DESC,h.Id DESC,i.Id DESC
            """:"""
            SELECT h.ReferenceNo,h.SaleDate,COALESCE(h.CustomerName,'Walk-in'),p.SKU,p.Name,i.Quantity,i.UnitPriceMinor
            FROM Sales h JOIN SaleItems i ON i.SaleId=h.Id JOIN Products p ON p.Id=i.ProductId
            ORDER BY h.SaleDate DESC,h.Id DESC,i.Id DESC
            """);
        using var r=cmd.ExecuteReader(); var rows=new List<InventoryEntry>();
        while(r.Read()) rows.Add(new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),
            r.GetInt64(5),r.GetInt64(6)/100m,r.GetInt64(5)*(r.GetInt64(6)/100m)));
        return rows;
    }
    public IReadOnlyList<InventoryMovement> Movements()
    {
        using var c=Open(); using var cmd=Cmd(c,null,"""
            SELECT m.CreatedAt,p.SKU,p.Name,m.MovementType,m.Quantity,COALESCE(h.ReferenceNo,s.ReferenceNo,'Manual')
            FROM StockMovements m JOIN Products p ON p.Id=m.ProductId
            LEFT JOIN PurchaseItems i ON i.Id=m.PurchaseItemId LEFT JOIN Purchases h ON h.Id=i.PurchaseId
            LEFT JOIN SaleItems j ON j.Id=m.SaleItemId LEFT JOIN Sales s ON s.Id=j.SaleId
            ORDER BY m.CreatedAt DESC,m.Id DESC
            """);
        using var r=cmd.ExecuteReader(); var rows=new List<InventoryMovement>();
        while(r.Read()) rows.Add(new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetInt64(4),r.GetString(5)));
        return rows;
    }
    public IReadOnlyList<InventoryReportRow> Report(bool lowOnly)
    {
        using var c=Open(); using var cmd=Cmd(c,null,$"""
            SELECT p.SKU,p.Name,g.Name,p.Unit,{Balance},p.ReorderLevel,p.CostPriceMinor,
              COALESCE((SELECT SUM(i.Quantity*i.UnitCostMinor) FROM PurchaseItems i WHERE i.ProductId=p.Id),0),
              COALESCE((SELECT SUM(i.Quantity*i.UnitPriceMinor) FROM SaleItems i WHERE i.ProductId=p.Id),0)
            FROM Products p JOIN Categories g ON p.CategoryId=g.Id
            WHERE ($low=0 OR (p.IsActive=1 AND {Balance}<=p.ReorderLevel))
            ORDER BY p.SKU
            """,("$low",lowOnly?1:0));
        using var r=cmd.ExecuteReader(); var rows=new List<InventoryReportRow>();
        while(r.Read()) rows.Add(new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),
            r.GetInt64(4),r.GetInt64(5),r.GetInt64(4)*(r.GetInt64(6)/100m),r.GetInt64(7)/100m,r.GetInt64(8)/100m));
        return rows;
    }
    public void Backup(string destination)
    {
        destination=Path.GetFullPath(destination);
        if(string.Equals(destination,factory.DatabasePath,StringComparison.OrdinalIgnoreCase) || File.Exists(destination))
            throw new IOException("Choose a new backup file; existing files cannot be overwritten.");
        using var c=Open();
        using(var file=new FileStream(destination,FileMode.CreateNew)) {}
        using var target=new SqliteConnection(new SqliteConnectionStringBuilder
        {DataSource=destination,Mode=SqliteOpenMode.ReadWrite,Pooling=false}.ToString());
        target.Open(); c.BackupDatabase(target);
        using var check=target.CreateCommand(); check.CommandText="PRAGMA integrity_check";
        if((string?)check.ExecuteScalar()!="ok") throw new IOException("Backup integrity verification failed.");
    }
}
