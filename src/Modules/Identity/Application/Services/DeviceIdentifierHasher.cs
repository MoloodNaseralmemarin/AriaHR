using System.Security.Cryptography;
using System.Text;

namespace AriaHR.Modules.Identity.Application.Services;

/// <summary>
/// Normalizes and hashes the client-generated device identifier. Only the hash is persisted;
/// the raw identifier never leaves the client request and is never stored or returned.
/// </summary>
public static class DeviceIdentifierHasher
{
    public const int MaxLength = 200;

    public static string Normalize(string deviceIdentifier)
    {
        return deviceIdentifier.Trim();
    }

    public static bool IsValid(string? deviceIdentifier)
    {
        if (string.IsNullOrWhiteSpace(deviceIdentifier))
        {
            return false;
        }

        string trimmed = deviceIdentifier.Trim();
        if (trimmed.Length == 0 || trimmed.Length > MaxLength)
        {
            return false;
        }

        foreach (char c in trimmed)
        {
            if (char.IsControl(c))
            {
                return false;
            }
        }

        return true;
    }

    public static string Hash(string deviceIdentifier)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(Normalize(deviceIdentifier));
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }
}
