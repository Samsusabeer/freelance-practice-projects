using SIMS.Domain.Inventory;

namespace SIMS.Application.Inventory;

public interface IProductService
{
    IReadOnlyList<Product> GetProducts(
        bool includeInactive = false,
        string? search = null,
        long? categoryId = null,
        bool lowStockOnly = false);

    Product? GetById(long productId);

    long Create(ProductInput input);

    void Update(
        long productId,
        ProductInput input);

    void SetActive(
        long productId,
        bool isActive);
}
