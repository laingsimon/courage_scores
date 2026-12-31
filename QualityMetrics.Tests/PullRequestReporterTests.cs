using System.Text.Json;
using NUnit.Framework;

namespace QualityMetrics.Tests;

[TestFixture]
public class PullRequestReporterTests
{
    [Test]
    public async Task PostsWarningsAndErrorsWithoutEditingOtherAuthors()
    {
        using var handler = new CommentsHandler("""[{"id":5,"user":{"login":"writer"},"body":"<!-- quality-metrics -->"},{"author_association":"NONE","body":"bypass quality warnings"}]""");
        using var client = new HttpClient(handler);

        await new PullRequestReporter(client, "owner/repo", 7).Publish([Example()], false);

        Assert.That(handler.Requests, Is.EqualTo(new[]
        {
            "GET /repos/owner/repo/issues/7/comments?per_page=100&page=1",
            "POST /repos/owner/repo/issues/7/comments",
        }));
        Assert.That(handler.Comment, Does.StartWith("<!-- quality-metrics -->").And.Contain("Old dependency").And.Contain("app.ts").And.Contain("Too long"));
    }

    [TestCase(true, "[]")]
    [TestCase(false, """[{"author_association":"OWNER","body":"bypass quality warnings"}]""")]
    public async Task BypassOnlyHidesWarnings(bool skipWarnings, string comments)
    {
        using var handler = new CommentsHandler(comments);
        using var client = new HttpClient(handler);

        await new PullRequestReporter(client, "owner/repo", 7).Publish([Example()], skipWarnings);

        Assert.That(handler.Comment, Does.Contain("Too long").And.Not.Contain("Old dependency"));
    }

    [Test]
    public async Task UpdatesExistingBotCommentOnLaterPageWhenFindingsClear()
    {
        var firstPage = JsonSerializer.Serialize(Enumerable.Repeat(new { body = "discussion" }, 100));
        using var handler = new CommentsHandler(firstPage, """[{"id":42,"user":{"login":"github-actions[bot]"},"body":"<!-- quality-metrics -->\nOld result"}]""");
        using var client = new HttpClient(handler);

        await new PullRequestReporter(client, "owner/repo", 7).Publish([], false);

        Assert.That(handler.Requests[1], Does.EndWith("page=2"));
        Assert.That(handler.Requests.Last(), Is.EqualTo("PATCH /repos/owner/repo/issues/comments/42"));
        Assert.That(handler.Comment, Does.Contain("No findings"));
    }

    [Test]
    public async Task DoesNotPostWhenClean()
    {
        using var handler = new CommentsHandler("[]");
        using var client = new HttpClient(handler);

        await new PullRequestReporter(client, "owner/repo", 7).Publish([], false);

        Assert.That(handler.Requests.Count, Is.EqualTo(1));
    }

    [Test]
    public async Task DoesNotRewriteAnUnchangedBotReport()
    {
        using var first = new CommentsHandler("[]");
        using var client = new HttpClient(first);
        await new PullRequestReporter(client, "owner/repo", 7).Publish([Example()], false);
        var page = JsonSerializer.Serialize(new[] { new { id = 1, user = new { login = "github-actions[bot]" }, body = first.Comment } });
        using var second = new CommentsHandler(page);
        using var rerun = new HttpClient(second);

        await new PullRequestReporter(rerun, "owner/repo", 7).Publish([Example()], false);

        Assert.That(second.Requests.Count, Is.EqualTo(1));
    }

    [Test]
    public void PropagatesFailedRequests()
    {
        using var handler = new CommentsHandler();
        using var client = new HttpClient(handler);

        Assert.That(() => new PullRequestReporter(client, "owner/repo", 7).Publish([Example()], false),
            Throws.TypeOf<HttpRequestException>());
    }

    private static Report Example()
    {
        var report = new Report("ClientApp", "app", "typescript");
        report.Errors.Add(new Finding("Too long", "app.ts"));
        report.Warnings.Add(new Finding("Old dependency"));
        return report;
    }
}
