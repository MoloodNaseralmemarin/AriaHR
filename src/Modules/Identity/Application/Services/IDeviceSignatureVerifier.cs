namespace AriaHR.Modules.Identity.Application.Services;

public interface IDeviceSignatureVerifier
{
    bool Verify(string publicKey, string keyAlgorithm, string data, string signatureBase64);

    /// <summary>Checks that the PEM public key is valid for the given algorithm (RS256 or ES256).</summary>
    bool IsValidPublicKey(string publicKey, string keyAlgorithm);

    /// <summary>Computes the stable server-side thumbprint of a PEM public key.</summary>
    string ComputeThumbprint(string publicKey);
}
