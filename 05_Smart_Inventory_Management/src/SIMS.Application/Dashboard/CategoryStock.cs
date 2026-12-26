namespace SIMS.Application.Dashboard;

public sealed record CategoryStock(
    long CategoryId,
    string CategoryName,
    long ProductCount,
    long StockUnits);
