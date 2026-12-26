namespace SIMS.Application.Inventory;

public sealed record SupplierInput(
    string Name,
    string? Phone,
    string? Email,
    string? Address);
