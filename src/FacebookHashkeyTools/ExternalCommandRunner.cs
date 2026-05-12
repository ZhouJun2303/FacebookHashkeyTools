using System.Diagnostics;
using System.Text;

namespace FacebookHashkeyTools;

public sealed record ExternalCommandResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    string FileName,
    IReadOnlyList<string> Arguments);

public static class ExternalCommandRunner
{
    public static ExternalCommandResult Run(string fileName, IEnumerable<string> arguments, int timeoutMilliseconds = 30000)
    {
        var argumentList = arguments.ToList();
        using var process = new Process();
        process.StartInfo.FileName = fileName;
        process.StartInfo.UseShellExecute = false;
        process.StartInfo.RedirectStandardOutput = true;
        process.StartInfo.RedirectStandardError = true;
        process.StartInfo.CreateNoWindow = true;
        process.StartInfo.StandardOutputEncoding = Encoding.Default;
        process.StartInfo.StandardErrorEncoding = Encoding.Default;

        foreach (var argument in argumentList)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        var output = new StringBuilder();
        var error = new StringBuilder();
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                output.AppendLine(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                error.AppendLine(e.Data);
            }
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        if (!process.WaitForExit(timeoutMilliseconds))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                // Best effort cleanup after timeout.
            }

            throw new TimeoutException($"{Path.GetFileName(fileName)} timed out.");
        }

        process.WaitForExit();
        return new ExternalCommandResult(
            process.ExitCode,
            output.ToString(),
            error.ToString(),
            fileName,
            argumentList);
    }
}
