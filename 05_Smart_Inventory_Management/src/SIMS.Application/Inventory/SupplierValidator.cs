using System.Net.Mail;

namespace SIMS.Application.Inventory;

public static class SupplierValidator
{
    public const int MaxNameLength = 150;
    public const int MaxPhoneLength = 50;
    public const int MaxEmailLength = 254;
    public const int MaxAddressLength = 500;

    public static SupplierInput NormalizeAndValidate(
        SupplierInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var name = NormalizeText(
            input.Name, "Supplier name", MaxNameLength);

        if (name is null)
        {
            throw new ArgumentException(
                "Supplier name is required.");
        }

        var phone = NormalizeText(
            input.Phone, "Phone", MaxPhoneLength);

        var email = NormalizeText(
            input.Email, "Email", MaxEmailLength);

        var address = NormalizeText(
            input.Address, "Address", MaxAddressLength,
            allowMultiline: true);

        if (email is not null &&
            (!MailAddress.TryCreate(email, out var parsed) ||
             !string.Equals(parsed.Address, email,
                 StringComparison.Ordinal)))
        {
            throw new ArgumentException(
                "Enter a valid email address.");
        }

        return new SupplierInput(
            name, phone, email, address);
    }

    public static void ValidateId(long supplierId)
    {
        if (supplierId <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(supplierId),
                "Supplier ID must be greater than zero.");
        }
    }

    private static string? NormalizeText(
        string? value,
        string field,
        int maxLength,
        bool allowMultiline = false)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var normalized = value.Trim();

        if (normalized.Length > maxLength)
        {
            throw new ArgumentException(
                $"{field} cannot exceed {maxLength} characters.");
        }

        foreach (var character in normalized)
        {
            if (char.IsControl(character) &&
                !(allowMultiline &&
                  (character == '\r' ||
                   character == '\n' ||
                   character == '\t')))
            {
                throw new ArgumentException(
                    $"{field} contains invalid characters.");
            }
        }

        return normalized;
    }
}
