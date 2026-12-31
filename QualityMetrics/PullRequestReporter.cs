using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace QualityMetrics;

internal sealed class PullRequestReporter(HttpClient client, string repository, int pullRequest)
{
    private const string Marker = "<!-- quality-metrics -->";
    private const string Bypass = "bypass quality warnings";

    public async Task Publish(IEnumerable<Report> reports, bool skipWarnings)
    {
        var issues = $"https://api.github.com/repos/{repository}/issues";
        var comments = $"{issues}/{pullRequest}/comments";
        long? existing = null;
        string? previous = null;

        for (var page = 1; ; page++)
        {
            var items = await client.GetFromJsonAsync<JsonElement[]>($"{comments}?per_page=100&page={page}")
                ?? throw new InvalidOperationException("Expected GitHub comments");
            foreach (var item in items)
            {
                var body = item.GetProperty("body").GetString() ?? "";
                if (body.StartsWith(Marker, StringComparison.Ordinal) &&
                    item.GetProperty("user").GetProperty("login").GetString() == "github-actions[bot]")
                {
                    existing = item.GetProperty("id").GetInt64();
                    previous = body;
                }

                if (body.Trim() == Bypass &&
                    item.GetProperty("author_association").GetString() is "OWNER" or "MEMBER" or "COLLABORATOR")
                {
                    skipWarnings = true;
                }
            }

            if (items.Length < 100)
            {
                break;
            }
        }

        var markdown = Format(reports, skipWarnings, existing.HasValue);
        if (markdown == null || markdown == previous)
        {
            return;
        }

        var payload = new { body = markdown };
        using var response = existing.HasValue
            ? await client.PatchAsJsonAsync($"{issues}/comments/{existing}", payload)
            : await client.PostAsJsonAsync(comments, payload);
        response.EnsureSuccessStatusCode();
    }

    private static string? Format(IEnumerable<Report> reports, bool skipWarnings, bool hasComment)
    {
        var lines = new StringBuilder();
        foreach (var project in reports)
        {
            foreach (var error in project.Errors)
            {
                lines.AppendLine($"Error | {error.Path ?? project.Path} | {error.Message}");
            }

            if (!skipWarnings)
            {
                foreach (var warning in project.Warnings)
                {
                    lines.AppendLine($"Warning | {warning.Path ?? project.Path} | {warning.Message}");
                }
            }
        }

        if (lines.Length == 0 && !hasComment)
        {
            return null;
        }

        var status = lines.Length == 0 ? "No findings to report." : $"<pre>{WebUtility.HtmlEncode(lines.ToString())}</pre>";
        var note = skipWarnings ? "Warnings bypassed." : $"Maintainers can comment `{Bypass}` and rerun to hide warnings.";
        return $"{Marker}\n### Quality metrics\n\n{status}\n\n{note}";
    }
}
