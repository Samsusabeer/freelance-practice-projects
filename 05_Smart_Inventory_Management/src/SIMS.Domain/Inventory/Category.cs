namespace SIMS.Domain.Inventory;

public sealed record Category(
    long Id,
    string Name,
    string? Description,
    bool IsActive);
