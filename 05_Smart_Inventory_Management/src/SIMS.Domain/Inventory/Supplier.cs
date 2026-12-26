namespace SIMS.Domain.Inventory;

public sealed record Supplier(
    long Id,
    string Name,
    string? Phone,
    string? Email,
    string? Address,
    bool IsActive);
