using System.Net;
using System.Text;

namespace Theorycraft.Ingestion.Tests.Fakes;

/// <summary>
/// Serves canned responses by request path and records every request.
/// Unknown paths return 404. No network access.
/// </summary>
public sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Dictionary<string, (HttpStatusCode Status, string Body)> _responses = new();

    public List<string> RequestedPaths { get; } = [];

    public FakeHttpMessageHandler Respond(string path, string body, HttpStatusCode status = HttpStatusCode.OK)
    {
        _responses[path] = (status, body);
        return this;
    }

    public HttpClient CreateClient() => new(this) { BaseAddress = new Uri("https://ddragon.test/") };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        RequestedPaths.Add(path);

        var response = _responses.TryGetValue(path, out var canned)
            ? new HttpResponseMessage(canned.Status) { Content = new StringContent(canned.Body, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.NotFound);

        return Task.FromResult(response);
    }
}
