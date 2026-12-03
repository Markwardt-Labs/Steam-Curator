namespace Markwardt.SteamCurator.Tests;

/// <summary>Answers requests without a network, and records them.</summary>
internal sealed class FakeHttp(Func<string, (HttpStatusCode Status, string Body)> respond) : HttpMessageHandler
{
    /// <summary>Gets the web API result header to answer with, or null to send none.</summary>
    public string? Result { get; init; }

    /// <summary>Gets what has been asked.</summary>
    public List<(HttpMethod Method, string Url, string Body, string Cookie)> Requests { get; } = [];

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        string cookie = request.Headers.TryGetValues("Cookie", out IEnumerable<string>? values) ? string.Join(";", values) : string.Empty;
        string url = request.RequestUri!.AbsoluteUri;
        Requests.Add((request.Method, url, body, cookie));
        (HttpStatusCode status, string response) = respond(url);
        HttpResponseMessage message = new(status) { Content = new StringContent(response) };
        if (Result is not null)
        {
            message.Headers.Add("X-eresult", Result);
        }

        return message;
    }
}
