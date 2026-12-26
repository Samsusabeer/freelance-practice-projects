namespace SIMS.Domain.Inventory;

public sealed record Product(
    long Id,
    string SKU,
    string Name,
    long CategoryId,
    string CategoryName,
    string Unit,
    long CostPriceMinor,
    long SellingPriceMinor,
    long ReorderLevel,
    long StockUnits,
    bool IsActive)
{
    public bool IsLowStock =>
        IsActive && StockUnits <= ReorderLevel;
}
