using NUnit.Framework;

namespace QualityMetrics.Tests;

[TestFixture]
public class ProcessorTests
{
    private string _root = null!;

    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory().FullName;
        File.WriteAllText(Path.Combine(_root, "Project.csproj"), "");
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_root, true);
    }

    [TestCase("cs", 450, 500)]
    [TestCase("ts", 450, 500)]
    [TestCase("tsx", 900, 1000)]
    public void CountsNonBlankLinesAndUsesStrictThresholds(string extension, int warning, int error)
    {
        File.WriteAllText(Path.Combine(_root, "package.json"), "{}");
        WriteFile($"ok.{extension}", warning);
        WriteFile($"warn.{extension}", warning + 1);
        WriteFile($"warn2.{extension}", error);
        WriteFile($"error.{extension}", error + 1);

        var reports = new Processor(new Options()).Scan(_root);

        var project = reports.Single(r => r.Type == (extension == "cs" ? "dotnet" : "typescript"));
        Assert.That(project.Warnings.Select(f => f.Path), Is.EquivalentTo(new[] { $"warn.{extension}", $"warn2.{extension}" }));
        Assert.That(project.Errors.Single().Path, Is.EqualTo($"error.{extension}"));
        Assert.That(project.Errors.Single().Message, Is.EqualTo($"{error + 1} non-empty lines (limit {error})"));
    }

    [Test]
    public void ReadsWorkflowThresholdsAndScopesNestedProjects()
    {
        var options = Options.Parse(["--cs", "1", "2", "--ts", "2", "3", "--tsx", "3", "4", "--pull-request", "17"]);
        WriteFile("Root.cs", 3);
        WriteFile("not-a-project.ts", 10);
        WriteFile("App/nested.ts", 3);
        WriteFile("App/component.tsx", 4);
        WriteFile("App/nested.js", 20);
        File.WriteAllText(Path.Combine(_root, "App", "package.json"), "{}");
        foreach (var dir in new[] { "bin", "obj", "dist", "node_modules", ".git", "coverage" })
        {
            WriteFile($"{dir}/Skip.cs", 50);
        }

        var reports = new Processor(options).Scan(_root);

        Assert.That(options.PullRequest, Is.EqualTo(17));
        Assert.That(reports.Count, Is.EqualTo(2));
        Assert.That(reports.Single(r => r.Path == ".").Errors.Single().Path, Is.EqualTo("Root.cs"));
        Assert.That(reports.Single(r => r.Name == "App").Warnings.Select(w => w.Path),
            Is.EquivalentTo(new[] { Path.Combine("App", "nested.ts"), Path.Combine("App", "component.tsx") }));
    }

    [TestCase("--cs 0 2", 0, 1)]
    [TestCase("--cs 2 0", 1, 0)]
    public void ZeroDisablesOneThreshold(string args, int warnings, int errors)
    {
        WriteFile("Small.cs", 1);
        WriteFile("Large.cs", 3);

        var report = new Processor(Options.Parse(args.Split(' '))).Scan(_root).Single();

        Assert.That(report.Warnings.Count, Is.EqualTo(warnings));
        Assert.That(report.Errors.Count, Is.EqualTo(errors));
        Assert.That(report.Warnings.Concat(report.Errors).Single().Message, Does.Contain("limit 2"));
    }

    [TestCase("--skip-sizes --pull-request 17")]
    [TestCase("--cs 0 0")]
    [TestCase("--ts 1 -1")]
    [TestCase("--cs 1")]
    [TestCase("--cs 3 2")]
    [TestCase("--ts -1 1")]
    [TestCase("--tsx a 2")]
    [TestCase("--pull-request")]
    [TestCase("--pull-request 0")]
    [TestCase("--unknown")]
    public void RejectsInvalidArguments(string args)
    {
        Assert.That(() => Options.Parse(args.Split(' ')), Throws.ArgumentException);
    }

    [Test]
    public void IncludesNpmFindingsEvenWhenSizesAreSkipped()
    {
        File.WriteAllText(Path.Combine(_root, "package.json"), "{}");
        WriteFile("app.ts", 600);
        var npm = new NpmChecks(command =>
        {
            Assert.That(command.WorkingDirectory, Is.EqualTo(_root));
            Assert.That(command.Environment.ContainsKey("GITHUB_TOKEN"), Is.False);
            Assert.That(command.Arguments, Does.EndWith(" --json"));
            return command.Arguments.Contains("outdated")
                ? (1, """{"foo":{"current":"1","latest":"2"},"bar":{"latest":"3"}}""")
                : (1, """{"vulnerabilities":{"abc":{"severity":"high"}}}""");
        });

        var reports = new Processor(Options.Parse(["--npm", "--skip-sizes"]), npm).Scan(_root);

        var project = reports.Single(r => r.Type == "typescript");
        Assert.That(project.Warnings.Select(w => w.Message), Is.EqualTo(new[] { "foo: 1 (latest 2)", "bar: missing (latest 3)" }));
        Assert.That(project.Errors.Single().Message, Is.EqualTo("abc: high vulnerability"));
    }

    [TestCase(1, """{"error":{"code":"E404"}}""")]
    [TestCase(2, "{}")]
    public void DoesNotReportRegistryFailuresAsClean(int code, string output)
    {
        var npm = new NpmChecks(_ => (code, output));
        Assert.That(() => npm.Check(_root, new Report("app", ".", "typescript")), Throws.InvalidOperationException);
    }

    private void WriteFile(string path, int count)
    {
        var fullPath = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllLines(fullPath, Enumerable.Repeat("line", count).Append("   ").Append(""));
    }
}
