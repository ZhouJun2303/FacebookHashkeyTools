using System.Text;
using System.Text.RegularExpressions;

namespace FacebookHashkeyTools;

public static partial class GradleSigningConfigReader
{
    private static readonly string[] IgnoredDirectoryNames =
    [
        ".gradle",
        "build",
        "Library",
        "Temp",
        "obj",
        "bin"
    ];

    public static IReadOnlyList<GradleSigningConfig> ReadFromDirectory(string projectDirectory)
    {
        if (!Directory.Exists(projectDirectory))
        {
            throw new DirectoryNotFoundException(projectDirectory);
        }

        var configs = new List<GradleSigningConfig>();
        foreach (var gradleFile in EnumerateFilesSkippingIgnored(projectDirectory, "build.gradle*")
                     .Where(path => Path.GetFileName(path).Equals("build.gradle", StringComparison.OrdinalIgnoreCase)
                         || Path.GetFileName(path).Equals("build.gradle.kts", StringComparison.OrdinalIgnoreCase))
                     .OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            configs.AddRange(ReadFromFile(gradleFile, projectDirectory));
        }

        return configs;
    }

    public static IReadOnlyList<GradleSigningConfig> ReadFromFile(string gradleFilePath, string projectRoot)
    {
        var text = File.ReadAllText(gradleFilePath);
        var gradleRoot = FindGradleRoot(gradleFilePath, projectRoot);
        var properties = LoadProperties(gradleRoot);
        var configs = new List<GradleSigningConfig>();

        foreach (var block in FindNamedBlocks(text, "signingConfigs"))
        {
            foreach (var child in FindChildConfigBlocks(block.Body))
            {
                configs.Add(ParseConfig(child.Name, child.Body, gradleFilePath, gradleRoot, properties));
            }
        }

        return configs;
    }

    private static GradleSigningConfig ParseConfig(
        string name,
        string body,
        string gradleFilePath,
        string projectRoot,
        IReadOnlyDictionary<string, string> properties)
    {
        var gradleDirectory = Path.GetDirectoryName(gradleFilePath) ?? projectRoot;
        var warnings = new List<string>();
        var storeFileExpression = GetPropertyExpression(body, "storeFile");
        var storeFile = ResolveStoreFile(storeFileExpression, projectRoot, gradleDirectory, properties, warnings);
        var storePassword = ResolveValue(GetPropertyExpression(body, "storePassword"), projectRoot, gradleDirectory, properties, warnings);
        var keyAlias = ResolveValue(GetPropertyExpression(body, "keyAlias"), projectRoot, gradleDirectory, properties, warnings);
        var keyPassword = ResolveValue(GetPropertyExpression(body, "keyPassword"), projectRoot, gradleDirectory, properties, warnings);

        return new GradleSigningConfig(
            name,
            gradleFilePath,
            storeFile,
            storeFileExpression,
            storePassword,
            keyAlias,
            keyPassword,
            warnings);
    }

    private static string? GetPropertyExpression(string body, string propertyName)
    {
        foreach (var line in body.Split(["\r\n", "\n"], StringSplitOptions.None))
        {
            var cleanLine = StripLineComment(line).Trim();
            if (cleanLine.Length == 0)
            {
                continue;
            }

            var setPrefix = Regex.Match(
                cleanLine,
                $@"^(?:this\.)?{Regex.Escape(propertyName)}\.set\s*\(",
                RegexOptions.CultureInvariant);

            if (setPrefix.Success)
            {
                var open = cleanLine.IndexOf('(', setPrefix.Index + setPrefix.Length - 1);
                var close = FindMatchingParen(cleanLine, open);
                if (close > open)
                {
                    return TrimExpression(cleanLine[(open + 1)..close]);
                }
            }

            var callPrefix = Regex.Match(
                cleanLine,
                $@"^(?:this\.)?{Regex.Escape(propertyName)}\s*\(",
                RegexOptions.CultureInvariant);

            if (callPrefix.Success)
            {
                var open = cleanLine.IndexOf('(', callPrefix.Index + callPrefix.Length - 1);
                var close = FindMatchingParen(cleanLine, open);
                if (close > open)
                {
                    return TrimExpression(cleanLine[(open + 1)..close]);
                }
            }

            var match = Regex.Match(
                cleanLine,
                $@"^(?:this\.)?{Regex.Escape(propertyName)}(?:\s*=\s*|\s+)(?<expr>.+?)\s*$",
                RegexOptions.CultureInvariant);

            if (match.Success)
            {
                return TrimExpression(match.Groups["expr"].Value);
            }
        }

        return null;
    }

    private static string? ResolveStoreFile(
        string? expression,
        string projectRoot,
        string gradleDirectory,
        IReadOnlyDictionary<string, string> properties,
        List<string> warnings)
    {
        var raw = ResolveValue(expression, projectRoot, gradleDirectory, properties, warnings);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        raw = ExpandKnownPathVariables(raw, projectRoot, gradleDirectory);
        var baseDirectory = expression?.Contains("rootProject.file", StringComparison.OrdinalIgnoreCase) == true
            ? projectRoot
            : gradleDirectory;

        try
        {
            return Path.GetFullPath(Path.IsPathRooted(raw) ? raw : Path.Combine(baseDirectory, raw));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            warnings.Add($"无法解析 storeFile 路径: {raw}");
            return raw;
        }
    }

    private static string? ResolveValue(
        string? expression,
        string projectRoot,
        string gradleDirectory,
        IReadOnlyDictionary<string, string> properties,
        List<string> warnings)
    {
        if (string.IsNullOrWhiteSpace(expression))
        {
            return null;
        }

        expression = TrimExpression(expression);

        var envName = MatchStringArgument(expression, "System.getenv")
            ?? MatchStringArgument(expression, "providers.environmentVariable");
        if (!string.IsNullOrWhiteSpace(envName))
        {
            return Environment.GetEnvironmentVariable(envName)
                ?? AddWarning(warnings, $"环境变量未找到: {envName}");
        }

        var fileInner = MatchFunctionArgument(expression, "rootProject.file")
            ?? MatchFunctionArgument(expression, "project.file")
            ?? MatchFunctionArgument(expression, "file");

        if (!string.IsNullOrWhiteSpace(fileInner))
        {
            return ResolveValue(fileInner, projectRoot, gradleDirectory, properties, warnings) ?? fileInner;
        }

        var propertyName = MatchStringArgument(expression, "project.property")
            ?? MatchStringArgument(expression, "property")
            ?? MatchStringArgument(expression, "findProperty")
            ?? MatchStringArgument(expression, "getProperty")
            ?? MatchStringArgument(expression, "providers.gradleProperty")
            ?? MatchStringArgument(expression, "gradleProperty")
            ?? MatchIndexProperty(expression);

        if (!string.IsNullOrWhiteSpace(propertyName))
        {
            return ResolvePropertyValue(propertyName, projectRoot, properties, warnings);
        }

        var quoted = ExtractQuotedString(expression);
        if (quoted is not null)
        {
            return ExpandKnownPathVariables(quoted, projectRoot, gradleDirectory);
        }

        var bare = expression.Trim();
        if (BareIdentifierRegex().IsMatch(bare))
        {
            return ResolvePropertyValue(bare, projectRoot, properties, warnings);
        }

        return bare;
    }

    private static string FindGradleRoot(string gradleFilePath, string projectRoot)
    {
        var scanRoot = Path.GetFullPath(projectRoot);
        var current = new DirectoryInfo(Path.GetDirectoryName(gradleFilePath) ?? scanRoot);

        while (current.Exists && IsInsideOrEqual(current.FullName, scanRoot))
        {
            if (File.Exists(Path.Combine(current.FullName, "settings.gradle"))
                || File.Exists(Path.Combine(current.FullName, "settings.gradle.kts")))
            {
                return current.FullName;
            }

            if (current.Parent is null)
            {
                break;
            }

            current = current.Parent;
        }

        return scanRoot;
    }

    private static bool IsInsideOrEqual(string path, string parent)
    {
        var fullPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var fullParent = Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return fullPath.Equals(fullParent, StringComparison.OrdinalIgnoreCase)
            || fullPath.StartsWith(fullParent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || fullPath.StartsWith(fullParent + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static string? ResolvePropertyValue(
        string name,
        string projectRoot,
        IReadOnlyDictionary<string, string> properties,
        List<string> warnings)
    {
        if (properties.TryGetValue(name, out var value))
        {
            return value;
        }

        var environmentValue = Environment.GetEnvironmentVariable(name);
        if (!string.IsNullOrWhiteSpace(environmentValue))
        {
            return environmentValue;
        }

        var fallback = FindProjectValue(projectRoot, name);
        if (!string.IsNullOrWhiteSpace(fallback))
        {
            warnings.Add($"属性 {name} 未在 properties/env 直接命中，已从项目文件后备搜索到。");
            return fallback;
        }

        return AddWarning(warnings, $"属性未找到: {name}");
    }

    private static IReadOnlyDictionary<string, string> LoadProperties(string projectRoot)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var file in EnumerateFilesSkippingIgnored(projectRoot, "*.properties")
                     .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                     .Take(300))
        {
            foreach (var (key, value) in ReadPropertiesFile(file))
            {
                values[key] = value;
            }
        }

        return values;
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
                    .Where(path => !IgnoredDirectoryNames.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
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

    private static IEnumerable<(string Key, string Value)> ReadPropertiesFile(string path)
    {
        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith('!'))
            {
                continue;
            }

            var separator = line.IndexOf('=');
            if (separator < 0)
            {
                separator = line.IndexOf(':');
            }

            if (separator <= 0)
            {
                continue;
            }

            var key = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim();
            yield return (key, UnescapeGradleString(value.Trim('"', '\'')));
        }
    }

    private static string? FindProjectValue(string projectRoot, string key)
    {
        foreach (var file in EnumerateFilesSkippingIgnored(projectRoot, "*.*")
                     .Where(IsTextLikeFile)
                     .Take(800))
        {
            string text;
            try
            {
                var info = new FileInfo(file);
                if (info.Length > 1024 * 1024)
                {
                    continue;
                }

                text = File.ReadAllText(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var value = MatchKeyValue(text, key);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    private static bool IsTextLikeFile(string file)
    {
        var name = Path.GetFileName(file);
        if (name.Equals("build.gradle", StringComparison.OrdinalIgnoreCase)
            || name.Equals("build.gradle.kts", StringComparison.OrdinalIgnoreCase)
            || name.Equals("gradle.properties", StringComparison.OrdinalIgnoreCase)
            || name.Equals("local.properties", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return Path.GetExtension(file).ToLowerInvariant() is ".properties" or ".env" or ".txt" or ".json" or ".xml" or ".gradle" or ".kts";
    }

    private static string? MatchKeyValue(string text, string key)
    {
        var escapedKey = Regex.Escape(key);
        var match = Regex.Match(
            text,
            $@"(?m)^\s*(?:export\s+)?{escapedKey}\s*(?:=|:)\s*(?<value>.+?)\s*$",
            RegexOptions.CultureInvariant);

        if (!match.Success)
        {
            match = Regex.Match(
                text,
                $@"(?m)^\s*[""']{escapedKey}[""']\s*(?:=|:)\s*[""']?(?<value>.+?)[""']?\s*,?\s*$",
                RegexOptions.CultureInvariant);
        }

        if (!match.Success)
        {
            return null;
        }

        var value = StripLineComment(match.Groups["value"].Value).Trim().TrimEnd(',').Trim().Trim('"', '\'');
        return string.IsNullOrWhiteSpace(value) ? null : UnescapeGradleString(value);
    }

    private static IEnumerable<NamedBlock> FindNamedBlocks(string text, string blockName)
    {
        var index = 0;
        while (index < text.Length)
        {
            var found = text.IndexOf(blockName, index, StringComparison.Ordinal);
            if (found < 0)
            {
                yield break;
            }

            var brace = text.IndexOf('{', found + blockName.Length);
            if (brace < 0)
            {
                yield break;
            }

            var end = FindMatchingBrace(text, brace);
            if (end < 0)
            {
                yield break;
            }

            yield return new NamedBlock(blockName, text[(brace + 1)..end]);
            index = end + 1;
        }
    }

    private static IEnumerable<NamedBlock> FindChildConfigBlocks(string signingConfigsBody)
    {
        var index = 0;
        while (index < signingConfigsBody.Length)
        {
            index = SkipWhitespaceAndComments(signingConfigsBody, index);
            if (index >= signingConfigsBody.Length)
            {
                yield break;
            }

            var parsed = TryParseChildHeader(signingConfigsBody, index);
            if (parsed is null)
            {
                index++;
                continue;
            }

            var (name, brace) = parsed.Value;
            var end = FindMatchingBrace(signingConfigsBody, brace);
            if (end < 0)
            {
                yield break;
            }

            yield return new NamedBlock(name, signingConfigsBody[(brace + 1)..end]);
            index = end + 1;
        }
    }

    private static (string Name, int Brace)? TryParseChildHeader(string text, int index)
    {
        var createMatch = Regex.Match(text[index..], @"^(?:create|getByName)\s*\(\s*[""'](?<name>[^""']+)[""']\s*\)\s*\{", RegexOptions.CultureInvariant);
        if (createMatch.Success)
        {
            return (createMatch.Groups["name"].Value, index + createMatch.Value.LastIndexOf('{'));
        }

        var nameMatch = Regex.Match(text[index..], @"^(?<name>[A-Za-z_][A-Za-z0-9_-]*)\s*\{", RegexOptions.CultureInvariant);
        if (nameMatch.Success)
        {
            return (nameMatch.Groups["name"].Value, index + nameMatch.Value.LastIndexOf('{'));
        }

        return null;
    }

    private static int FindMatchingBrace(string text, int openBraceIndex)
    {
        var depth = 0;
        char? quote = null;
        var escaped = false;
        var lineComment = false;
        var blockComment = false;

        for (var i = openBraceIndex; i < text.Length; i++)
        {
            var ch = text[i];
            var next = i + 1 < text.Length ? text[i + 1] : '\0';

            if (lineComment)
            {
                if (ch is '\r' or '\n')
                {
                    lineComment = false;
                }
                continue;
            }

            if (blockComment)
            {
                if (ch == '*' && next == '/')
                {
                    blockComment = false;
                    i++;
                }
                continue;
            }

            if (quote is not null)
            {
                if (escaped)
                {
                    escaped = false;
                    continue;
                }

                if (ch == '\\')
                {
                    escaped = true;
                    continue;
                }

                if (ch == quote)
                {
                    quote = null;
                }

                continue;
            }

            if (ch == '/' && next == '/')
            {
                lineComment = true;
                i++;
                continue;
            }

            if (ch == '/' && next == '*')
            {
                blockComment = true;
                i++;
                continue;
            }

            if (ch is '"' or '\'')
            {
                quote = ch;
                continue;
            }

            if (ch == '{')
            {
                depth++;
            }
            else if (ch == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private static int SkipWhitespaceAndComments(string text, int index)
    {
        while (index < text.Length)
        {
            if (char.IsWhiteSpace(text[index]))
            {
                index++;
                continue;
            }

            if (index + 1 < text.Length && text[index] == '/' && text[index + 1] == '/')
            {
                index = text.IndexOf('\n', index);
                if (index < 0)
                {
                    return text.Length;
                }
                continue;
            }

            break;
        }

        return index;
    }

    private static string StripLineComment(string line)
    {
        var quote = '\0';
        var escaped = false;
        for (var i = 0; i + 1 < line.Length; i++)
        {
            var ch = line[i];
            if (quote != '\0')
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (ch == '\\')
                {
                    escaped = true;
                }
                else if (ch == quote)
                {
                    quote = '\0';
                }
                continue;
            }

            if (ch is '"' or '\'')
            {
                quote = ch;
                continue;
            }

            if (ch == '/' && line[i + 1] == '/')
            {
                return line[..i];
            }
        }

        return line;
    }

    private static string? MatchFunctionArgument(string expression, string functionName)
    {
        var functionIndex = expression.IndexOf(functionName, StringComparison.Ordinal);
        if (functionIndex < 0)
        {
            return null;
        }

        if (functionIndex > 0 && (char.IsLetterOrDigit(expression[functionIndex - 1]) || expression[functionIndex - 1] == '_'))
        {
            return null;
        }

        var open = expression.IndexOf('(', functionIndex + functionName.Length);
        if (open < 0)
        {
            return null;
        }

        var close = FindMatchingParen(expression, open);
        return close > open ? TrimExpression(expression[(open + 1)..close]) : null;
    }

    private static string? MatchStringArgument(string expression, string functionName)
    {
        var argument = MatchFunctionArgument(expression, functionName);
        if (string.IsNullOrWhiteSpace(argument))
        {
            return null;
        }

        argument = TrimExpression(argument);
        var quoted = ExtractQuotedString(argument);
        if (!string.IsNullOrWhiteSpace(quoted))
        {
            return quoted;
        }

        return BareIdentifierRegex().IsMatch(argument) ? argument : null;
    }

    private static int FindMatchingParen(string text, int openParenIndex)
    {
        var depth = 0;
        char? quote = null;
        var escaped = false;

        for (var i = openParenIndex; i < text.Length; i++)
        {
            var ch = text[i];
            if (quote is not null)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (ch == '\\')
                {
                    escaped = true;
                }
                else if (ch == quote)
                {
                    quote = null;
                }

                continue;
            }

            if (ch is '"' or '\'')
            {
                quote = ch;
                continue;
            }

            if (ch == '(')
            {
                depth++;
            }
            else if (ch == ')')
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private static string? MatchIndexProperty(string expression)
    {
        var match = Regex.Match(expression, @"\[\s*[""'](?<key>[^""']+)[""']\s*\]", RegexOptions.CultureInvariant);
        return match.Success ? match.Groups["key"].Value : null;
    }

    private static string? ExtractQuotedString(string expression)
    {
        var match = Regex.Match(expression, @"[""'](?<value>(?:\\.|[^""'\\])*)[""']", RegexOptions.CultureInvariant);
        return match.Success ? UnescapeGradleString(match.Groups["value"].Value) : null;
    }

    private static string ExpandKnownPathVariables(string value, string projectRoot, string gradleDirectory)
    {
        return value
            .Replace("${rootDir}", projectRoot, StringComparison.OrdinalIgnoreCase)
            .Replace("$rootDir", projectRoot, StringComparison.OrdinalIgnoreCase)
            .Replace("${projectDir}", gradleDirectory, StringComparison.OrdinalIgnoreCase)
            .Replace("$projectDir", gradleDirectory, StringComparison.OrdinalIgnoreCase);
    }

    private static string UnescapeGradleString(string value)
    {
        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (ch != '\\' || i + 1 >= value.Length)
            {
                builder.Append(ch);
                continue;
            }

            var next = value[++i];
            builder.Append(next switch
            {
                '\\' => '\\',
                '\'' => '\'',
                '"' => '"',
                _ => "\\" + next
            });
        }

        return builder.ToString();
    }

    private static string TrimExpression(string expression)
    {
        expression = expression.Trim().TrimEnd(',').Trim();
        return Regex.Replace(expression, @"\s+as\s+[A-Za-z_][A-Za-z0-9_.<>?]*\s*$", "", RegexOptions.CultureInvariant).Trim();
    }

    private static string? AddWarning(List<string> warnings, string warning)
    {
        warnings.Add(warning);
        return null;
    }

    private static bool IsIgnoredPath(string projectRoot, string path)
    {
        var relativePath = Path.GetRelativePath(projectRoot, path);
        var parts = relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return parts.Any(part => IgnoredDirectoryNames.Contains(part, StringComparer.OrdinalIgnoreCase));
    }

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_.-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex BareIdentifierRegex();

    private sealed record NamedBlock(string Name, string Body);
}
