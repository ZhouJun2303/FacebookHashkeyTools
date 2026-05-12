namespace FacebookHashkeyTools;

public static class AndroidKeystoreReader
{
    public static IReadOnlyList<KeystoreCertificateResult> Read(
        string keystorePath,
        string storePassword,
        AndroidOfficialTools tools,
        string? alias = null)
    {
        if (!File.Exists(keystorePath))
        {
            throw new FileNotFoundException("Keystore file was not found.", keystorePath);
        }

        if (string.IsNullOrWhiteSpace(storePassword))
        {
            throw new InvalidDataException("请输入签名文件密码。");
        }

        var arguments = new List<string>
        {
            "-list",
            "-v",
            "-keystore",
            keystorePath,
            "-storepass",
            storePassword
        };

        if (!string.IsNullOrWhiteSpace(alias))
        {
            arguments.Add("-alias");
            arguments.Add(alias);
        }

        var result = ExternalCommandRunner.Run(tools.KeyTool, arguments);
        if (result.ExitCode != 0)
        {
            throw new InvalidDataException($"keytool failed: {GetCommandError(result)}");
        }

        var certificates = AndroidOfficialToolOutputParser.ParseKeystoreCertificates(result.StandardOutput + result.StandardError);
        if (certificates.Count == 0)
        {
            throw new InvalidDataException("keytool did not output a SHA1 certificate fingerprint for this keystore.");
        }

        return certificates;
    }

    private static string GetCommandError(ExternalCommandResult result)
    {
        var message = string.Join(Environment.NewLine, new[] { result.StandardError, result.StandardOutput }
            .Where(text => !string.IsNullOrWhiteSpace(text)));

        return string.IsNullOrWhiteSpace(message) ? $"exit code {result.ExitCode}" : message.Trim();
    }
}
