using System.Globalization;
using System.Text;

namespace AriaHR.Modules.Organization.Application.Helpers;

/// <summary>
/// Normalizes center identity values before comparison and persistence.
/// Names collapse whitespace, codes are trimmed (comparisons are case-insensitive),
/// and phone numbers are reduced to a canonical digit form.
/// </summary>
public static class OrganizationValueNormalizer
{
    public static string NormalizeName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return string.Join(
            ' ',
            value.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    public static string NormalizeCode(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : NormalizeDigits(value).Trim();
    }

    public static string? NormalizePhone(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var digits = NormalizeDigits(value).Trim();
        var builder = new StringBuilder(digits.Length);

        foreach (var character in digits)
        {
            if (char.IsDigit(character))
            {
                builder.Append(character);
            }
        }

        var normalized = builder.ToString();

        if (normalized.StartsWith("0098", StringComparison.Ordinal) && normalized.Length > 4)
        {
            normalized = "0" + normalized[4..];
        }
        else if (normalized.StartsWith("98", StringComparison.Ordinal) && normalized.Length == 12)
        {
            normalized = "0" + normalized[2..];
        }
        else if (normalized.StartsWith("9", StringComparison.Ordinal) && normalized.Length == 10)
        {
            normalized = "0" + normalized;
        }

        return normalized.Length == 0 ? null : normalized;
    }

    private static string NormalizeDigits(string value)
    {
        var builder = new StringBuilder(value.Length);

        foreach (var character in value)
        {
            builder.Append(character switch
            {
                >= '\u06F0' and <= '\u06F9' => (char)('0' + (character - '\u06F0')),
                >= '\u0660' and <= '\u0669' => (char)('0' + (character - '\u0660')),
                _ => character,
            });
        }

        return builder.ToString().Normalize(NormalizationForm.FormKC);
    }
}
