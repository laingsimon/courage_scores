using System.Diagnostics;
using System.Text.Json;

namespace QualityMetrics;

internal sealed class NpmChecks
{
    private readonly Func<ProcessStartInfo, (int ExitCode, string Output)> _run;

    public NpmChecks() : this(Run)
    {
    }

    internal NpmChecks(Func<ProcessStartInfo, (int ExitCode, string Output)> run)
    {
        _run = run;
    }

    public void Check(string directory, Report report)
    {
        var outdated = RunNpm(directory, "outdated");
        foreach (var package in outdated.EnumerateObject())
        {
            var current = package.Value.TryGetProperty("current", out var version) ? version.GetString() : "missing";
            report.Warnings.Add(new Finding($"{package.Name}: {current} (latest {package.Value.GetProperty("latest")})"));
        }

        var audit = RunNpm(directory, "audit");
        foreach (var package in audit.GetProperty("vulnerabilities").EnumerateObject())
        {
            report.Errors.Add(new Finding($"{package.Name}: {package.Value.GetProperty("severity")} vulnerability"));
        }
    }

    private JsonElement RunNpm(string directory, string command)
    {
        var windows = OperatingSystem.IsWindows();
        var start = new ProcessStartInfo(windows ? "cmd.exe" : "npm")
        {
            Arguments = (windows ? "/d /c npm " : "") + command + " --json",
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        start.Environment.Remove("GITHUB_TOKEN");
        var (exitCode, output) = _run(start);
        // npm exits with 1 for findings as well as some registry errors.
        var result = JsonSerializer.Deserialize<JsonElement>(output);
        if (exitCode is not (0 or 1) ||
            (result.TryGetProperty("error", out var error) && error.TryGetProperty("code", out _)))
        {
            throw new InvalidOperationException($"npm {command} failed in {directory}");
        }

        return result;
    }

    private static (int, string) Run(ProcessStartInfo start)
    {
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output);
    }
}
