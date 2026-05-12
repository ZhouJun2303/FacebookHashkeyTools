using System.Security.Cryptography;

namespace FacebookHashkeyTools;

public static class Cli
{
    public static Task<int> RunAsync(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length == 0 || args.Any(IsHelp))
        {
            WriteUsage(output);
            return Task.FromResult(args.Length == 0 ? 1 : 0);
        }

        var json = false;
        var certificateOnly = false;
        var files = new List<string>();

        foreach (var arg in args)
        {
            switch (arg)
            {
                case "--json":
                    json = true;
                    break;
                case "--cert-only":
                    certificateOnly = true;
                    break;
                default:
                    files.Add(arg);
                    break;
            }
        }

        if (files.Count == 0)
        {
            error.WriteLine("Missing APK file path.");
            WriteUsage(error);
            return Task.FromResult(1);
        }

        var failures = 0;
        foreach (var file in files)
        {
            try
            {
                var result = HashKeyCalculator.FromPackage(file);
                if (json)
                {
                    output.WriteLine(result.ToJson());
                }
                else if (certificateOnly)
                {
                    foreach (var certificate in result.Certificates)
                    {
                        output.WriteLine(certificate.FacebookHashKey);
                    }
                }
                else
                {
                    WriteHumanOutput(output, result);
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or CryptographicException or UnauthorizedAccessException)
            {
                failures++;
                error.WriteLine($"{file}: {ex.Message}");
            }
        }

        return Task.FromResult(failures == 0 ? 0 : 2);
    }

    private static bool IsHelp(string arg) => arg is "-h" or "--help" or "/?";

    private static void WriteUsage(TextWriter writer)
    {
        writer.WriteLine("Facebook Android Hash Key Tool");
        writer.WriteLine();
        writer.WriteLine("Usage:");
        writer.WriteLine("  fbhashkey <release.apk> [more files...]");
        writer.WriteLine("  fbhashkey --cert-only <release.apk>");
        writer.WriteLine("  fbhashkey --json <release.apk>");
        writer.WriteLine();
        writer.WriteLine("Uses Unity keytool/aapt tools for stable, accurate output.");
    }

    private static void WriteHumanOutput(TextWriter output, PackageHashKeyResult result)
    {
        output.WriteLine($"File: {result.FilePath}");
        output.WriteLine($"Signature source: {result.SignatureSource}");
        output.WriteLine($"Package name: {result.AppInfo.PackageName ?? "(not found)"}");
        output.WriteLine($"Class name: {result.AppInfo.ClassName ?? "(not found)"}");

        if (!string.IsNullOrWhiteSpace(result.AppInfo.Error))
        {
            output.WriteLine($"Manifest warning: {result.AppInfo.Error}");
        }

        for (var i = 0; i < result.Certificates.Count; i++)
        {
            var certificate = result.Certificates[i];
            output.WriteLine();
            output.WriteLine($"Certificate #{i + 1}");
            output.WriteLine($"  Facebook Hash Key: {certificate.FacebookHashKey}");
            output.WriteLine($"  SHA-1 fingerprint: {FormatSha1(certificate.Sha1Fingerprint)}");
            output.WriteLine($"  Subject: {certificate.Subject ?? "(not reported by keytool)"}");
            if (!string.IsNullOrWhiteSpace(certificate.Issuer))
            {
                output.WriteLine($"  Issuer: {certificate.Issuer}");
            }

            if (certificate.NotBefore is not null && certificate.NotAfter is not null)
            {
                output.WriteLine($"  Valid from: {certificate.NotBefore:yyyy-MM-dd HH:mm:ss zzz}");
                output.WriteLine($"  Valid to:   {certificate.NotAfter:yyyy-MM-dd HH:mm:ss zzz}");
            }
        }
    }

    private static string FormatSha1(string sha1)
    {
        return string.Join(":", Enumerable.Range(0, sha1.Length / 2).Select(i => sha1.Substring(i * 2, 2)));
    }
}
