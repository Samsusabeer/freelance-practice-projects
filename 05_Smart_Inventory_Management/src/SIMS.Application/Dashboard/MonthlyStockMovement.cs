namespace SIMS.Application.Dashboard;

public sealed record MonthlyStockMovement(
    DateOnly Month,
    long StockIn,
    long StockOut);
