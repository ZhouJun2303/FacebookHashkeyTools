using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace FacebookHashkeyTools;

public static class FacebookHashKeyConverter
{
    public static CertificateHashKeyResult FromCertificateBytes(byte[] certificateBytes)
    {
        using var sha1 = SHA1.Create();
        var hash = sha1.ComputeHash(certificateBytes);
        using var certificate = X509CertificateLoader.LoadCertificate(certificateBytes);

        return new CertificateHashKeyResult(
            Convert.ToBase64String(hash),
            Convert.ToHexString(hash),
            certificate.Subject,
            certificate.Issuer,
            certificate.NotBefore,
            certificate.NotAfter);
    }

    public static CertificateHashKeyResult FromSha1Fingerprint(string sha1Fingerprint, string? subject)
    {
        var normalized = NormalizeSha1Fingerprint(sha1Fingerprint);
        var hash = Convert.FromHexString(normalized);

        return new CertificateHashKeyResult(
            Convert.ToBase64String(hash),
            normalized,
            subject,
            null,
            null,
            null);
    }

    public static string NormalizeSha1Fingerprint(string sha1Fingerprint)
    {
        var hex = new string(sha1Fingerprint.Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant();
        if (hex.Length != 40)
        {
            throw new InvalidDataException($"Invalid SHA1 fingerprint: {sha1Fingerprint}");
        }

        return hex;
    }
}
