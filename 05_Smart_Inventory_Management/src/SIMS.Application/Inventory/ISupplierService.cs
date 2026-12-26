using SIMS.Domain.Inventory;

namespace SIMS.Application.Inventory;

public interface ISupplierService
{
    IReadOnlyList<Supplier> GetSuppliers(
        bool includeInactive = false,
        string? search = null);

    Supplier? GetById(long supplierId);

    long Create(SupplierInput input);

    void Update(long supplierId, SupplierInput input);

    void SetActive(long supplierId, bool isActive);
}
