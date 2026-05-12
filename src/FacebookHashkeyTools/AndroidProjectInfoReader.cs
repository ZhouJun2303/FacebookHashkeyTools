using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace FacebookHashkeyTools;

public static partial class AndroidProjectInfoReader
{
    public static AndroidAppInfo ReadFromDirectory(string projectDirectory)
    {
        if (!Directory.Exists(projectDirectory))
        {
            throw new DirectoryNotFoundException(projectDirectory);
        }

        var gradleFiles = EnumerateFilesSkippingIgnored(projectDirectory, "build.gradle*")
            .Where(path => Path.GetFileName(path).Equals("build.gradle", StringComparison.OrdinalIgnoreCase)
                || Path.GetFileName(path).Equals("build.gradle.kts", StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => path.Contains($"{Path.DirectorySeparatorChar}app{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var packageName = gradleFiles
            .Select(ReadApplicationId)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

        var manifestFiles = EnumerateFilesSkippingIgnored(projectDirectory, "AndroidManifest.xml")
            .OrderBy(path => path.Contains($"{Path.DirectorySeparatorChar}src{Path.DirectorySeparatorChar}main{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var manifestPackage = manifestFiles
            .Select(ReadManifestPackageName)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

        packageName ??= manifestPackage;

        foreach (var manifest in manifestFiles)
        {
            var className = ReadLauncherClassName(manifest, packageName ?? manifestPackage);
            if (!string.IsNullOrWhiteSpace(className))
            {
                return new AndroidAppInfo(
                    packageName,
                    className,
                    className,
                    manifest,
                    null);
            }
        }

        return new AndroidAppInfo(
            packageName,
            null,
            null,
            manifestFiles.FirstOrDefault() ?? "Android project",
            packageName is null ? "未从 Android 项目解析到 PackageName / ClassName。" : "未从 AndroidManifest.xml 解析到启动 ClassName。");
    }

    private static string? ReadApplicationId(string gradleFile)
    {
        var text = File.ReadAllText(gradleFile);
        return MatchGradleValue(text, "applicationId")
            ?? MatchGradleValue(text, "namespace");
    }

    private static string? MatchGradleValue(string text, string propertyName)
    {
        var match = Regex.Match(
            text,
            $@"(?m)^\s*{Regex.Escape(propertyName)}(?:\s*=\s*|\s+)([""'])(?<value>[^""']+)\1",
            RegexOptions.CultureInvariant);

        return match.Success ? match.Groups["value"].Value.Trim() : null;
    }

    private static string? ReadManifestPackageName(string manifestPath)
    {
        try
        {
            var document = XDocument.Load(manifestPath);
            return document.Root?.Attribute("package")?.Value;
        }
        catch
        {
            return null;
        }
    }

    private static string? ReadLauncherClassName(string manifestPath, string? packageName)
    {
        try
        {
            var document = XDocument.Load(manifestPath);
            XNamespace android = "http://schemas.android.com/apk/res/android";

            foreach (var activity in document.Descendants().Where(element => element.Name.LocalName is "activity" or "activity-alias"))
            {
                var hasLauncher = activity
                    .Elements()
                    .Where(element => element.Name.LocalName == "intent-filter")
                    .Any(filter => filter.Elements().Any(element => element.Name.LocalName == "action"
                            && element.Attribute(android + "name")?.Value == "android.intent.action.MAIN")
                        && filter.Elements().Any(element => element.Name.LocalName == "category"
                            && element.Attribute(android + "name")?.Value == "android.intent.category.LAUNCHER"));

                if (!hasLauncher)
                {
                    continue;
                }

                var rawName = activity.Attribute(android + "targetActivity")?.Value
                    ?? activity.Attribute(android + "name")?.Value;

                return NormalizeClassName(rawName, packageName);
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    private static string? NormalizeClassName(string? className, string? packageName)
    {
        if (string.IsNullOrWhiteSpace(className))
        {
            return null;
        }

        if (className.StartsWith('.'))
        {
            return string.IsNullOrWhiteSpace(packageName) ? className : packageName + className;
        }

        if (className.Contains('.'))
        {
            return className;
        }

        return string.IsNullOrWhiteSpace(packageName) ? className : $"{packageName}.{className}";
    }

    private static IEnumerable<string> EnumerateFilesSkippingIgnored(string root, string searchPattern)
    {
        var pending = new Queue<string>();
        pending.Enqueue(Path.GetFullPath(root));

        while (pending.Count > 0)
        {
            var directory = pending.Dequeue();

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(directory, searchPattern)
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or DirectoryNotFoundException)
            {
                continue;
            }

            foreach (var file in files)
            {
                yield return file;
            }

            IEnumerable<string> directories;
            try
            {
                directories = Directory.EnumerateDirectories(directory)
                    .Where(path => !IsIgnoredDirectory(Path.GetFileName(path)))
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or DirectoryNotFoundException)
            {
                continue;
            }

            foreach (var child in directories)
            {
                pending.Enqueue(child);
            }
        }
    }

    private static bool IsIgnoredDirectory(string name)
    {
        return name.Equals(".gradle", StringComparison.OrdinalIgnoreCase)
            || name.Equals("build", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Library", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Temp", StringComparison.OrdinalIgnoreCase)
            || name.Equals("obj", StringComparison.OrdinalIgnoreCase)
            || name.Equals("bin", StringComparison.OrdinalIgnoreCase);
    }
}
