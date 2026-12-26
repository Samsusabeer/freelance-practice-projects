namespace SIMS.Application.Dashboard;

public interface ICategoryStockService
{
    IReadOnlyList<CategoryStock> GetCategoryStock();
}
