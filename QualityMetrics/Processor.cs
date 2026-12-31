namespace QualityMetrics;

internal sealed class Processor(Options options, NpmChecks? npm = null)
{
    private readonly NpmChecks _npm = npm ?? new NpmChecks();

    public List<Report> Scan(string root)
    {
        var reports = new List<Report>();
        ScanDirectory(root, root, reports, null, null);
        return reports;
    }

    // Keep nested projects separate (for example, CourageScores/ClientApp).
    private void ScanDirectory(string root, string directory, List<Report> reports, Report? dotnet, Report? typescript)
    {
        if (Directory.EnumerateFiles(directory, "*.csproj").Any())
        {
            dotnet = new Report(Path.GetFileName(directory), Path.GetRelativePath(root, directory), "dotnet");
            reports.Add(dotnet);
        }

        if (File.Exists(Path.Combine(directory, "package.json")))
        {
            typescript = new Report(Path.GetFileName(directory), Path.GetRelativePath(root, directory), "typescript");
            reports.Add(typescript);
            if (options.Npm)
            {
                _npm.Check(directory, typescript);
            }
        }

        if (!options.SkipSizes)
        {
            foreach (var file in Directory.EnumerateFiles(directory))
            {
                var extension = Path.GetExtension(file);
                var project = extension == ".cs" ? dotnet : typescript;
                if (project == null || !options.Limits.TryGetValue(extension, out var limit))
                {
                    continue;
                }

                var lines = File.ReadLines(file).Count(line => !string.IsNullOrWhiteSpace(line));
                var isError = limit.Error > 0 && lines > limit.Error;
                if (isError || (limit.Warning > 0 && lines > limit.Warning))
                {
                    var findings = isError ? project.Errors : project.Warnings;
                    var threshold = isError ? limit.Error : limit.Warning;
                    findings.Add(new Finding($"{lines} non-empty lines (limit {threshold})", Path.GetRelativePath(root, file)));
                }
            }
        }

        foreach (var child in new DirectoryInfo(directory).EnumerateDirectories())
        {
            if (child.Name is ".git" or "node_modules" or "bin" or "obj" or "dist" or "coverage"
                || child.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                continue;
            }

            ScanDirectory(root, child.FullName, reports, dotnet, typescript);
        }
    }
}
