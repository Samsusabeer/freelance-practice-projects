namespace SIMS.Application.Dashboard;

public interface IMonthlyStockService
{
    IReadOnlyList<MonthlyStockMovement> GetMonthlyMovements(
        DateOnly referenceDate,
        int months = 6);
}
