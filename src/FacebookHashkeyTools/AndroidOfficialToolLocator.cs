namespace FacebookHashkeyTools;

public sealed record AndroidOfficialTools(
    string DisplayName,
    string? UnityRoot,
    string KeyTool,
    string? Aapt,
    string? BuildToolsVersion)
{
    public override string ToString()
    {
        return DisplayName;
    }
}

public static class AndroidOfficialToolLocator
{
    private const string DefaultUnityInstallRoot = @"D:\Unity";

    public static AndroidOfficialTools Find()
    {
        return FindAll().FirstOrDefault()
            ?? CreatePathToolchain()
            ?? throw new InvalidDataException("未找到 keytool。请确认 D:\\Unity 下安装了带 Android Build Support 的 Unity，或把 keytool 加入 PATH。");
    }

    public static AndroidOfficialTools FindByUnityRoot(string unityRoot)
    {
        var toolchain = CreateUnityToolchain(unityRoot);
        if (toolchain is null)
        {
            throw new InvalidDataException($"所选 Unity 未找到 Android keytool: {unityRoot}");
        }

        return toolchain;
    }

    public static IReadOnlyList<AndroidOfficialTools> FindAll(string unityInstallRoot = DefaultUnityInstallRoot)
    {
        var toolchains = new List<AndroidOfficialTools>();

        if (Directory.Exists(unityInstallRoot))
        {
            foreach (var unityDirectory in Directory.GetDirectories(unityInstallRoot, "Unity *", SearchOption.TopDirectoryOnly))
            {
                var toolchain = CreateUnityToolchain(unityDirectory);
                if (toolchain is not null)
                {
                    toolchains.Add(toolchain);
                }
            }
        }

        return toolchains
            .OrderByDescending(toolchain => ParseUnityVersion(Path.GetFileName(toolchain.UnityRoot ?? "")))
            .ThenByDescending(toolchain => ParseVersion(toolchain.BuildToolsVersion))
            .ToList();
    }

    private static AndroidOfficialTools? CreateUnityToolchain(string unityRoot)
    {
        var androidPlayer = Path.Combine(unityRoot, "Editor", "Data", "PlaybackEngines", "AndroidPlayer");
        var keyTool = Path.Combine(androidPlayer, "OpenJDK", "bin", "keytool.exe");
        if (!File.Exists(keyTool))
        {
            keyTool = Path.Combine(androidPlayer, "OpenJDK", "jre", "bin", "keytool.exe");
        }

        if (!File.Exists(keyTool))
        {
            return null;
        }

        var (aapt, buildToolsVersion) = FindBestAapt(Path.Combine(androidPlayer, "SDK", "build-tools"));
        var unityName = Path.GetFileName(unityRoot);
        var displayName = string.IsNullOrWhiteSpace(buildToolsVersion)
            ? unityName
            : $"{unityName}  (Build-Tools {buildToolsVersion})";

        return new AndroidOfficialTools(displayName, unityRoot, keyTool, aapt, buildToolsVersion);
    }

    private static AndroidOfficialTools? CreatePathToolchain()
    {
        var keyTool = FindInPath("keytool.exe") ?? FindInPath("keytool");
        if (keyTool is null)
        {
            return null;
        }

        var aapt = FindInPath("aapt.exe") ?? FindInPath("aapt");
        return new AndroidOfficialTools("System PATH keytool", null, keyTool, aapt, null);
    }

    private static (string? Aapt, string? BuildToolsVersion) FindBestAapt(string buildToolsRoot)
    {
        if (!Directory.Exists(buildToolsRoot))
        {
            return (null, null);
        }

        foreach (var directory in Directory.GetDirectories(buildToolsRoot).OrderByDescending(path => ParseVersion(Path.GetFileName(path))))
        {
            var aapt = Path.Combine(directory, "aapt.exe");
            if (File.Exists(aapt))
            {
                return (aapt, Path.GetFileName(directory));
            }
        }

        return (null, null);
    }

    private static string? FindInPath(string fileName)
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        foreach (var directory in path.Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                continue;
            }

            var candidate = Path.Combine(directory.Trim(), fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static Version ParseUnityVersion(string unityName)
    {
        var raw = unityName.Replace("Unity", "", StringComparison.OrdinalIgnoreCase).Trim();
        var digits = new string(raw.TakeWhile(ch => char.IsDigit(ch) || ch == '.').ToArray());
        return ParseVersion(digits);
    }

    private static Version ParseVersion(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return new Version(0, 0);
        }

        var parts = value
            .Split('.', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => new string(part.TakeWhile(char.IsDigit).ToArray()))
            .Where(part => !string.IsNullOrWhiteSpace(part))
            .Select(int.Parse)
            .ToList();

        while (parts.Count < 2)
        {
            parts.Add(0);
        }

        while (parts.Count < 4)
        {
            parts.Add(0);
        }

        return new Version(parts[0], parts[1], parts[2], parts[3]);
    }
}
