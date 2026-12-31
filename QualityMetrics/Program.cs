using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QualityMetrics;

internal static class Program
{
    public static async Task Main(string[] args)
    {
        using var client = new HttpClient();
        await Run(args, Directory.GetCurrentDirectory(), Console.Out, client, Environment.GetEnvironmentVariable);
    }

    internal static async Task Run(string[] args, string root, TextWriter output, HttpClient client, Func<string, string?> environment)
    {
        var options = Options.Parse(args);
        var reports = new Processor(options).Scan(root);
        output.WriteLine(JsonSerializer.Serialize(reports, new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        }));

        if (options.PullRequest is not int number)
        {
            return;
        }

        var repository = environment("GITHUB_REPOSITORY");
        var token = environment("GITHUB_TOKEN");
        if (string.IsNullOrWhiteSpace(repository) || string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException("Reporting to a PR requires GITHUB_REPOSITORY and GITHUB_TOKEN");
        }

        client.DefaultRequestHeaders.UserAgent.ParseAdd("QualityMetrics/1.0");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        await new PullRequestReporter(client, repository, number).Publish(reports, options.SkipWarnings);
    }
}
