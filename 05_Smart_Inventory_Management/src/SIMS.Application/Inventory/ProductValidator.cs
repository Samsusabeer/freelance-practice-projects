namespace SIMS.Application.Inventory;

public static class ProductValidator
{
    public const int MaxSkuLength = 50;
    public const int MaxNameLength = 150;
    public const int MaxUnitLength = 20;

    public static ProductInput NormalizeAndValidate(
        ProductInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var sku = ValidateText(
            input.SKU,
            "SKU",
            MaxSkuLength);

        var name = ValidateText(
            input.Name,
            "Product name",
            MaxNameLength);

        var unit = ValidateText(
            input.Unit,
            "Unit",
            MaxUnitLength).ToUpperInvariant();

        CategoryValidator.ValidateId(
            input.CategoryId);

        if (input.CostPriceMinor < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(input.CostPriceMinor),
                "Cost price cannot be negative.");
        }

        if (input.SellingPriceMinor < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(input.SellingPriceMinor),
                "Selling price cannot be negative.");
        }

        if (input.ReorderLevel < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(input.ReorderLevel),
                "Reorder level cannot be negative.");
        }

        return new ProductInput(
            sku,
            name,
            input.CategoryId,
            unit,
            input.CostPriceMinor,
            input.SellingPriceMinor,
            input.ReorderLevel);
    }

    public static void ValidateId(long productId)
    {
        if (productId <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(productId),
                "Product ID must be positive.");
        }
    }

    private static string ValidateText(
        string? value,
        string fieldName,
        int maxLength)
    {
        var normalized = value?.Trim();

        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new ArgumentException(
                $"{fieldName} is required.");
        }

        if (normalized.Length > maxLength)
        {
            throw new ArgumentException(
                $"{fieldName} cannot exceed " +
                $"{maxLength} characters.");
        }

        if (normalized.Any(char.IsControl))
        {
            throw new ArgumentException(
                $"{fieldName} contains invalid characters.");
        }

        return normalized;
    }
}
