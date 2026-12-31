using System.Net;
using System.Text.Json;

namespace QualityMetrics.Tests;

internal class CommentsHandler(params string[] pages) : HttpMessageHandler
{
    public List<string> Requests { get; } = [];
    public string? Comment { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add($"{request.Method} {request.RequestUri!.PathAndQuery}");
        if (request.Method == HttpMethod.Get)
        {
            return pages.Length == 0
                ? new HttpResponseMessage(HttpStatusCode.Forbidden)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(pages[Requests.Count - 1]) };
        }

        var content = await request.Content!.ReadAsStringAsync(cancellationToken);
        Comment = JsonSerializer.Deserialize<JsonElement>(content).GetProperty("body").GetString();
        return new HttpResponseMessage(HttpStatusCode.Created);
    }
}
