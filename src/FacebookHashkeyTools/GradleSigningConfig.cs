namespace FacebookHashkeyTools;

public sealed record GradleSigningConfig(
    string Name,
    string GradleFilePath,
    string? StoreFilePath,
    string? StoreFileExpression,
    string? StorePassword,
    string? KeyAlias,
    string? KeyPassword,
    IReadOnlyList<string> Warnings)
{
    public override string ToString()
    {
        var file = StoreFilePath ?? StoreFileExpression ?? "(no storeFile)";
        return $"{Name} - {file} ({Path.GetFileName(GradleFilePath)})";
    }
}
