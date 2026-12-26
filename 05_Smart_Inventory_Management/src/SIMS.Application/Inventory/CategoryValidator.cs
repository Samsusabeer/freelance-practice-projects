namespace SIMS.Application.Inventory;

public static class CategoryValidator
{
    public const int MaxNameLength = 100;
    public const int MaxDescriptionLength = 500;

    public static CategoryInput NormalizeAndValidate(
        CategoryInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var name = input.Name?.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException(
                "Category name is required.",
                nameof(input));
        }

        if (name.Length > MaxNameLength)
        {
            throw new ArgumentException(
                $"Category name cannot exceed {MaxNameLength} characters.",
                nameof(input));
        }

        if (name.Any(char.IsControl))
        {
            throw new ArgumentException(
                "Category name contains invalid control characters.",
                nameof(input));
        }

        var description = input.Description?.Trim();

        if (string.IsNullOrWhiteSpace(description))
        {
            description = null;
        }

        if (description is not null &&
            description.Length > MaxDescriptionLength)
        {
            throw new ArgumentException(
                $"Description cannot exceed {MaxDescriptionLength} characters.",
                nameof(input));
        }

        if (description is not null &&
            description.Contains('\0'))
        {
            throw new ArgumentException(
                "Description contains invalid characters.",
                nameof(input));
        }

        return new CategoryInput(name, description);
    }

    public static void ValidateId(long categoryId)
    {
        if (categoryId <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(categoryId),
                "Category ID must be positive.");
        }
    }
}
