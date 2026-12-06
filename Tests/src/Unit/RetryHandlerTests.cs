namespace Markwardt.SteamCurator.Tests;

public sealed class RetryHandlerTests
{
    private readonly List<HttpMethod> sent = [];
    private int failures;

    [Fact]
    public async Task SendsAReadAgainWhenItsConnectionFails()
    {
        failures = 2;
        using HttpClient http = Client(3);

        using HttpResponseMessage response = await http.GetAsync("https://example.com/", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, sent.Count);
    }

    [Fact]
    public async Task GivesUpAfterTheAttemptsAndPassesOnTheFailure()
    {
        failures = 10;
        using HttpClient http = Client(3);

        await Assert.ThrowsAsync<HttpRequestException>(() => http.GetAsync("https://example.com/", TestContext.Current.CancellationToken));

        Assert.Equal(3, sent.Count);
    }

    [Fact]
    public async Task NeverSendsAWriteTwice()
    {
        failures = 1;
        using HttpClient http = Client(3);

        await Assert.ThrowsAsync<HttpRequestException>(() => http.PostAsync("https://example.com/", new StringContent("x"), TestContext.Current.CancellationToken));

        Assert.Equal([HttpMethod.Post], sent);
    }

    [Fact]
    public async Task StopsWaitingOnceCanceled()
    {
        failures = 10;
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();
        using HttpClient http = Client(3);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => http.GetAsync("https://example.com/", cancellation.Token));

        Assert.True(sent.Count <= 1);
    }

    private HttpClient Client(int attempts)
        => new(new RetryHandler(new Failing(this), attempts, TimeSpan.Zero));

    private sealed class Failing(RetryHandlerTests owner) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            owner.sent.Add(request.Method);
            if (owner.sent.Count <= owner.failures)
            {
                throw new HttpRequestException("Connection reset.");
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
