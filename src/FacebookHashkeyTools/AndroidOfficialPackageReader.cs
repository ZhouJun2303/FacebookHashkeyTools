namespace FacebookHashkeyTools;

public static class AndroidOfficialPackageReader
{
    public static PackageHashKeyResult Read(string filePath)
    {
        return Read(filePath, AndroidOfficialToolLocator.Find());
    }

    public static PackageHashKeyResult Read(string filePath, AndroidOfficialTools tools)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Package file was not found.", filePath);
        }

        if (!Path.GetExtension(filePath).Equals(".apk", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("请拖入最终签名后的 Release APK。AAB 不是最终安装包，不能稳定代表 Facebook 推广需要的签名证书和入口 ClassName。");
        }

        var certificates = ReadCertificates(filePath, tools);
        var appInfo = ReadAppInfo(filePath, tools);

        return new PackageHashKeyResult(
            Path.GetFullPath(filePath),
            $"keytool ({tools.DisplayName})",
            appInfo,
            certificates);
    }

    private static IReadOnlyList<CertificateHashKeyResult> ReadCertificates(string apkPath, AndroidOfficialTools tools)
    {
        var result = ExternalCommandRunner.Run(tools.KeyTool, ["-printcert", "-jarfile", apkPath, "-v"]);
        if (result.ExitCode != 0)
        {
            throw new InvalidDataException($"keytool failed: {GetCommandError(result)}");
        }

        var certificates = AndroidOfficialToolOutputParser.ParseKeyToolCertificates(result.StandardOutput + result.StandardError);
        if (certificates.Count == 0)
        {
            throw new InvalidDataException("keytool did not output a SHA1 certificate fingerprint.");
        }

        return certificates;
    }

    private static AndroidAppInfo ReadAppInfo(string apkPath, AndroidOfficialTools tools)
    {
        if (string.IsNullOrWhiteSpace(tools.Aapt))
        {
            return new AndroidAppInfo(
                null,
                null,
                null,
                "Android SDK aapt",
                "所选 Unity 未找到 aapt，无法读取 Package Name / ClassName。");
        }

        var result = ExternalCommandRunner.Run(tools.Aapt, ["dump", "badging", apkPath]);
        if (result.ExitCode != 0)
        {
            return new AndroidAppInfo(
                null,
                null,
                null,
                "Android SDK aapt",
                $"aapt dump badging failed: {GetCommandError(result)}");
        }

        return AndroidOfficialToolOutputParser.ParseAaptBadging(result.StandardOutput + result.StandardError);
    }

    private static string GetCommandError(ExternalCommandResult result)
    {
        var message = string.Join(Environment.NewLine, new[] { result.StandardError, result.StandardOutput }
            .Where(text => !string.IsNullOrWhiteSpace(text)));

        return string.IsNullOrWhiteSpace(message) ? $"exit code {result.ExitCode}" : message.Trim();
    }
}
