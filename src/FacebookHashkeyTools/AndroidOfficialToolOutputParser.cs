using System.Text.RegularExpressions;

namespace FacebookHashkeyTools;

public static partial class AndroidOfficialToolOutputParser
{
    public static IReadOnlyList<CertificateHashKeyResult> ParseKeyToolCertificates(string output)
    {
        var signers = new List<KeyToolSigner>();
        var current = new KeyToolSigner(1);

        foreach (var line in SplitLines(output))
        {
            var signerMatch = KeyToolSignerRegex().Match(line);
            if (signerMatch.Success)
            {
                if (current.HasData)
                {
                    signers.Add(current);
                }

                current = new KeyToolSigner(int.Parse(signerMatch.Groups["index"].Value));
                continue;
            }

            ReadCommonKeyToolLine(current, line);
        }

        if (current.HasData)
        {
            signers.Add(current);
        }

        return signers
            .Where(signer => !string.IsNullOrWhiteSpace(signer.Sha1))
            .OrderBy(signer => signer.Index)
            .Select(signer => FacebookHashKeyConverter.FromSha1Fingerprint(signer.Sha1!, signer.Subject))
            .ToList();
    }

    public static IReadOnlyList<KeystoreCertificateResult> ParseKeystoreCertificates(string output)
    {
        var entries = new List<KeyToolSigner>();
        var current = new KeyToolSigner(1);

        foreach (var line in SplitLines(output))
        {
            var aliasMatch = KeyToolAliasRegex().Match(line);
            if (aliasMatch.Success)
            {
                if (current.HasData)
                {
                    entries.Add(current);
                }

                current = new KeyToolSigner(entries.Count + 1)
                {
                    Alias = aliasMatch.Groups["alias"].Value.Trim()
                };
                continue;
            }

            ReadCommonKeyToolLine(current, line);
        }

        if (current.HasData)
        {
            entries.Add(current);
        }

        return entries
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Sha1))
            .Select(entry =>
            {
                var alias = string.IsNullOrWhiteSpace(entry.Alias) ? "(unknown)" : entry.Alias;
                return new KeystoreCertificateResult(
                    alias,
                    FacebookHashKeyConverter.FromSha1Fingerprint(entry.Sha1!, entry.Subject));
            })
            .ToList();
    }

    private static void ReadCommonKeyToolLine(KeyToolSigner current, string line)
    {
            var ownerMatch = KeyToolOwnerRegex().Match(line);
            if (ownerMatch.Success)
            {
                current.Subject = ownerMatch.Groups["subject"].Value.Trim();
                return;
            }

            current.Subject ??= TryReadSubjectFallback(line);

            var sha1Match = KeyToolSha1Regex().Match(line);
            if (sha1Match.Success)
            {
                current.Sha1 = sha1Match.Groups["sha1"].Value.Trim();
            }
    }

    public static AndroidAppInfo ParseAaptBadging(string output)
    {
        string? packageName = null;
        string? className = null;

        foreach (var line in SplitLines(output))
        {
            packageName ??= MatchQuotedValue(line, "package:", "name");
            className ??= MatchQuotedValue(line, "launchable-activity:", "name");
        }

        return new AndroidAppInfo(
            packageName,
            className,
            className,
            "aapt dump badging",
            string.IsNullOrWhiteSpace(className) ? "aapt did not report launchable-activity." : null);
    }

    private static string? MatchQuotedValue(string line, string prefix, string key)
    {
        if (!line.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var match = QuotedValueRegex(key).Match(line);
        return match.Success ? match.Groups["value"].Value : null;
    }

    private static IEnumerable<string> SplitLines(string text)
    {
        return text.Split(["\r\n", "\n"], StringSplitOptions.None);
    }

    [GeneratedRegex(@"^\s*(?:Signer|签名者)\s*#(?<index>\d+)\s*:", RegexOptions.CultureInvariant)]
    private static partial Regex KeyToolSignerRegex();

    [GeneratedRegex(@"^\s*(?:Owner|所有者)\s*:\s*(?<subject>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyToolOwnerRegex();

    [GeneratedRegex(@"^\s*(?:Alias name|别名|别名名称)\s*:\s*(?<alias>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyToolAliasRegex();

    [GeneratedRegex(@"^\s*SHA1\s*:\s*(?<sha1>[0-9A-Fa-f:]+)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyToolSha1Regex();

    private sealed class KeyToolSigner(int index)
    {
        public int Index { get; } = index;
        public string? Alias { get; set; }
        public string? Subject { get; set; }
        public string? Sha1 { get; set; }
        public bool HasData => !string.IsNullOrWhiteSpace(Alias)
            || !string.IsNullOrWhiteSpace(Subject)
            || !string.IsNullOrWhiteSpace(Sha1);
    }

    private static Regex QuotedValueRegex(string key)
    {
        return new Regex($@"\b{Regex.Escape(key)}='(?<value>[^']*)'", RegexOptions.CultureInvariant);
    }

    private static string? TryReadSubjectFallback(string line)
    {
        var cnIndex = line.IndexOf("CN=", StringComparison.Ordinal);
        if (cnIndex < 0 || line.Contains("SHA", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return line[cnIndex..].Trim();
    }
}
