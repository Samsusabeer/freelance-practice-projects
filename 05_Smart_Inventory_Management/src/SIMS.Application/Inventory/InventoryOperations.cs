namespace SIMS.Application.Inventory;

public sealed record InventoryProduct(long Id, string SKU, string Name, long Stock,
    long CostMinor, long PriceMinor)
{
    public string Label => $"{SKU} - {Name} (stock: {Stock:N0})";
}
public sealed record InventorySupplier(long Id, string Name)
{
    public string Label => $"{Name} (#{Id})";
}
public sealed record InventoryEntry(string Reference, string Date, string Party,
    string SKU, string Product, long Quantity, decimal UnitPrice, decimal Total);
public sealed record InventoryMovement(string Date, string SKU, string Product, string Direction,
    long Quantity, string Reference);
public sealed record InventoryReportRow(string SKU, string Product, string Category, string Unit,
    long Stock, long ReorderLevel, decimal StockValue, decimal Purchases, decimal Sales);
public interface IInventoryOperations
{
    IReadOnlyList<InventoryProduct> Products();
    IReadOnlyList<InventorySupplier> Suppliers();
    string PostPurchase(long supplierId, long productId, long quantity, long priceMinor, DateOnly date);
    string PostSale(string? customer, long productId, long quantity, long priceMinor, DateOnly date);
    IReadOnlyList<InventoryEntry> Entries(bool purchase);
    IReadOnlyList<InventoryMovement> Movements();
    IReadOnlyList<InventoryReportRow> Report(bool lowOnly);
    void Backup(string destination);
}
