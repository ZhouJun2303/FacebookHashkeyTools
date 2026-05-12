namespace FacebookHashkeyTools;

public sealed record AndroidAppInfo(
    string? PackageName,
    string? ClassName,
    string? LauncherComponentName,
    string ManifestSource,
    string? Error)
{
    public bool HasClassName => !string.IsNullOrWhiteSpace(ClassName);
}
