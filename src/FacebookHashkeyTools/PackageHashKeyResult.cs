using System.Text.Json;

namespace FacebookHashkeyTools;

public sealed record CertificateHashKeyResult(
    string FacebookHashKey,
    string Sha1Fingerprint,
    string? Subject,
    string? Issuer,
    DateTime? NotBefore,
    DateTime? NotAfter);

public sealed record PackageHashKeyResult(
    string FilePath,
    string SignatureSource,
    AndroidAppInfo AppInfo,
    IReadOnlyList<CertificateHashKeyResult> Certificates)
{
    public string ToJson()
    {
        return JsonSerializer.Serialize(this, new JsonSerializerOptions
        {
            WriteIndented = false
        });
    }
}
