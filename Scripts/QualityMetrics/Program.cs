using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

var root = Directory.GetCurrentDirectory();
var reports = new List<Report>();
Scan(root, null, null);
Console.WriteLine(JsonSerializer.Serialize(reports, new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
}));

// Keep nested projects separate (e.g. CourageScores/ClientApp).
void Scan(string directory, Report? dotnet, Report? typescript)
{
    if (Directory.EnumerateFiles(directory, "*.csproj").Any())
    {
        dotnet = AddProject(directory, "dotnet");
    }

    if (File.Exists(Path.Combine(directory, "package.json")))
    {
        typescript = AddProject(directory, "typescript");
        if (args.Contains("--npm"))
        {
            CheckPackages(directory, typescript);
        }
    }

    foreach (var file in Directory.EnumerateFiles(directory))
    {
        var extension = Path.GetExtension(file);
        var project = extension switch
        {
            ".cs" => dotnet,
            ".ts" or ".tsx" => typescript,
            _ => null,
        };
        if (project == null)
        {
            continue;
        }

        var limit = extension == ".tsx" ? 1000 : 500;
        var lines = File.ReadLines(file).Count(line => !string.IsNullOrWhiteSpace(line));
        if (lines > limit * 9 / 10)
        {
            var findings = lines > limit ? project.Errors : project.Warnings;
            findings.Add(new Finding($"{lines} non-empty lines (limit {limit})", Path.GetRelativePath(root, file)));
        }
    }

    foreach (var child in new DirectoryInfo(directory).EnumerateDirectories())
    {
        if (child.Name is ".git" or "node_modules" or "bin" or "obj" or "dist" or "coverage"
            || child.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            continue;
        }

        Scan(child.FullName, dotnet, typescript);
    }
}

Report AddProject(string directory, string type)
{
    var report = new Report(Path.GetFileName(directory), Path.GetRelativePath(root, directory), type);
    reports.Add(report);
    return report;
}

static void CheckPackages(string directory, Report report)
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

static JsonElement RunNpm(string directory, string command)
{
    var windows = OperatingSystem.IsWindows();
    var start = new ProcessStartInfo(windows ? "cmd.exe" : "npm")
    {
        Arguments = (windows ? "/d /c npm " : "") + command + " --json",
        WorkingDirectory = directory,
        RedirectStandardOutput = true,
        UseShellExecute = false,
    };
    using var process = Process.Start(start)!;
    var output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    // npm exits with 1 for findings as well as some registry errors.
    var result = JsonSerializer.Deserialize<JsonElement>(output);
    if (process.ExitCode is not (0 or 1) ||
        (result.TryGetProperty("error", out var error) && error.TryGetProperty("code", out _)))
    {
        throw new InvalidOperationException($"npm {command} failed in {directory}: {output}");
    }

    return result;
}

internal record Finding(string Message, string? Path = null);

internal record Report(string Name, string Path, string Type)
{
    public List<Finding> Warnings { get; } = [];
    public List<Finding> Errors { get; } = [];
}
