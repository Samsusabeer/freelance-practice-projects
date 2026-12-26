using SIMS.Domain.Inventory;

namespace SIMS.Application.Inventory;

public interface ICategoryService
{
    IReadOnlyList<Category> GetCategories(
        bool includeInactive = false,
        string? search = null);

    Category? GetById(long categoryId);

    long Create(CategoryInput input);

    void Update(
        long categoryId,
        CategoryInput input);

    void SetActive(
        long categoryId,
        bool isActive);
}
