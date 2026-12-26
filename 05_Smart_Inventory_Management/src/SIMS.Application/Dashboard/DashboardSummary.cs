namespace SIMS.Application.Dashboard;

public sealed record DashboardSummary(
    long TotalProducts,
    long StockUnits,
    long LowStockProducts,
    long TotalSuppliers);
