namespace SIMS.Application.Inventory;

public sealed record ProductInput(
    string SKU,
    string Name,
    long CategoryId,
    string Unit,
    long CostPriceMinor,
    long SellingPriceMinor,
    long ReorderLevel);
