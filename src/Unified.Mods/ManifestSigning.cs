using System.Security.Cryptography;

namespace Unified.Mods;

public static class ManifestSigning
{
    public static string CreatePrivateKeyPem()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return key.ExportPkcs8PrivateKeyPem();
    }

    public static byte[] ExportPublicKey(string privateKeyPem)
    {
        using var key = Import(privateKeyPem);
        return key.ExportSubjectPublicKeyInfo();
    }

    public static string Fingerprint(ReadOnlySpan<byte> publicKeySpki) =>
        Convert.ToHexString(SHA256.HashData(publicKeySpki)).ToLowerInvariant();

    /// <summary>Sign the exact manifest bytes. Do not parse and reserialize before verification.</summary>
    public static byte[] Sign(ReadOnlySpan<byte> manifestBytes, string privateKeyPem)
    {
        using var key = Import(privateKeyPem);
        return key.SignData(manifestBytes, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
    }

    public static void Verify(ReadOnlySpan<byte> manifestBytes, ReadOnlySpan<byte> signature,
        ReadOnlySpan<byte> publicKeySpki, string pinnedPublicKeySha256)
    {
        byte[] pin;
        try { pin = Convert.FromHexString(pinnedPublicKeySha256); }
        catch (Exception e) when (e is FormatException or ArgumentNullException)
        { throw new CryptographicException("Invalid pinned public-key SHA-256.", e); }
        if (pin.Length != 32 || !CryptographicOperations.FixedTimeEquals(pin, SHA256.HashData(publicKeySpki)))
            throw new CryptographicException("Server MOD signing key does not match the trusted fingerprint.");
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(publicKeySpki, out var read);
        EnsureP256(key);
        if (read != publicKeySpki.Length || signature.Length != 64 ||
            !key.VerifyData(manifestBytes, signature, HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new CryptographicException("Invalid MOD manifest signature.");
    }

    public static async Task WriteSignedManifestAsync(ModManifest manifest, string privateKeyPem,
        string outputDirectory, CancellationToken cancellationToken = default)
    {
        ManifestValidation.Validate(manifest);
        var bytes = ManifestValidation.Serialize(manifest);
        var signature = Sign(bytes, privateKeyPem);
        var publicKey = ExportPublicKey(privateKeyPem);
        Directory.CreateDirectory(outputDirectory);
        // Publish into a fresh directory, then switch your HTTP server's release root.
        // These three files must never be updated in-place while clients fetch them.
        foreach (var name in new[] { "manifest.json", "manifest.sig", "manifest.pub" })
            if (File.Exists(Path.Combine(outputDirectory, name)))
                throw new IOException("Publish the signed manifest into a fresh release directory.");
        await File.WriteAllBytesAsync(Path.Combine(outputDirectory, "manifest.pub"), publicKey, cancellationToken);
        await File.WriteAllBytesAsync(Path.Combine(outputDirectory, "manifest.sig"), signature, cancellationToken);
        await File.WriteAllBytesAsync(Path.Combine(outputDirectory, "manifest.json"), bytes, cancellationToken);
    }

    private static ECDsa Import(string pem)
    {
        var key = ECDsa.Create();
        try { key.ImportFromPem(pem); EnsureP256(key); return key; }
        catch { key.Dispose(); throw; }
    }

    private static void EnsureP256(ECDsa key)
    {
        if (key.KeySize != 256 || key.ExportParameters(false).Curve.Oid.Value != ECCurve.NamedCurves.nistP256.Oid.Value)
            throw new CryptographicException("Only ECDSA NIST P-256 signing keys are supported.");
    }
}
