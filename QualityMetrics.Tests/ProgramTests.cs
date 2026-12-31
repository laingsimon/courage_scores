using System.Text.Json;
using NUnit.Framework;

namespace QualityMetrics.Tests;

[TestFixture]
public class ProgramTests
{
    private string _root = null!;

    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory().FullName;
        File.WriteAllText(Path.Combine(_root, "App.csproj"), "");
        File.WriteAllLines(Path.Combine(_root, "App.cs"), ["one", "two"]);
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_root, true);
    }

    [Test]
    public async Task DefaultRunIsLocalAndDoesNotReadCredentials()
    {
        using var handler = new CommentsHandler();
        using var client = new HttpClient(handler);
        using var output = new StringWriter();

        await Program.Run([], _root, output, client, _ => throw new InvalidOperationException());

        var project = JsonSerializer.Deserialize<JsonElement>(output.ToString())[0];
        Assert.That(project.GetProperty("type").GetString(), Is.EqualTo("dotnet"));
        Assert.That(project.GetProperty("errors").GetArrayLength(), Is.Zero);
        Assert.That(handler.Requests, Is.Empty);
    }

    [Test]
    public async Task WorkflowCanHideWarningsWithoutAlteringTheJsonReport()
    {
        using var handler = new CommentsHandler("[]");
        using var client = new HttpClient(handler);
        using var output = new StringWriter();

        await Program.Run(["--pull-request", "9", "--cs", "1", "2", "--skip-warnings"], _root, output, client,
            key => key == "GITHUB_REPOSITORY" ? "owner/repo" : "fake-token");

        Assert.That(handler.Requests.Single(), Does.Contain("/repos/owner/repo/issues/9/comments"));
        Assert.That(handler.Comment, Is.Null);
        Assert.That(client.DefaultRequestHeaders.Authorization!.Scheme, Is.EqualTo("Bearer"));
        Assert.That(output.ToString(), Does.Contain("App.cs").And.Not.Contain("fake-token"));
    }

    [TestCase("GITHUB_TOKEN")]
    [TestCase("GITHUB_REPOSITORY")]
    public void MissingSettingsDoNotSendAnyRequests(string missing)
    {
        using var handler = new CommentsHandler();
        using var client = new HttpClient(handler);

        Assert.That(() => Program.Run(["--pull-request", "9"], _root, TextWriter.Null, client,
            key => key == missing ? null : "value"), Throws.InvalidOperationException);
        Assert.That(handler.Requests, Is.Empty);
    }
}
