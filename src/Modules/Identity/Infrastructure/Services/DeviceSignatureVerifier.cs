using AriaHR.Modules.Identity.Application.Services;
using System.Security.Cryptography;
using System.Text;

namespace AriaHR.Modules.Identity.Infrastructure.Services;

public class DeviceSignatureVerifier : IDeviceSignatureVerifier
{
    public bool Verify(string publicKey, string keyAlgorithm, string data, string signatureBase64)
    {
        if (string.IsNullOrWhiteSpace(publicKey) ||
            string.IsNullOrWhiteSpace(keyAlgorithm) ||
            string.IsNullOrWhiteSpace(data) ||
            string.IsNullOrWhiteSpace(signatureBase64))
        {
            return false;
        }

        byte[] signature;
        try
        {
            signature = Convert.FromBase64String(signatureBase64);
        }
        catch
        {
            return false;
        }

        byte[] dataBytes = Encoding.UTF8.GetBytes(data);

        try
        {
            if (keyAlgorithm.Equals("RS256", StringComparison.OrdinalIgnoreCase))
            {
                using var rsa = RSA.Create();
                rsa.ImportFromPem(publicKey);
                return rsa.VerifyData(dataBytes, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }

            if (keyAlgorithm.Equals("ES256", StringComparison.OrdinalIgnoreCase))
            {
                using var ecdsa = ECDsa.Create();
                ecdsa.ImportFromPem(publicKey);
                return ecdsa.VerifyData(dataBytes, signature, HashAlgorithmName.SHA256);
            }
        }
        catch
        {
            return false;
        }

        return false;
    }

    public bool IsValidPublicKey(string publicKey, string keyAlgorithm)
    {
        if (string.IsNullOrWhiteSpace(publicKey) || string.IsNullOrWhiteSpace(keyAlgorithm))
        {
            return false;
        }

        try
        {
            if (keyAlgorithm.Equals("RS256", StringComparison.OrdinalIgnoreCase))
            {
                using var rsa = RSA.Create();
                rsa.ImportFromPem(publicKey);
                return rsa.KeySize >= 2048;
            }

            if (keyAlgorithm.Equals("ES256", StringComparison.OrdinalIgnoreCase))
            {
                using var ecdsa = ECDsa.Create();
                ecdsa.ImportFromPem(publicKey);
                return ecdsa.KeySize == 256;
            }
        }
        catch
        {
            return false;
        }

        return false;
    }

    public string ComputeThumbprint(string publicKey)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(publicKey.Trim());
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }
}
