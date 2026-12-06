namespace Markwardt.SteamCurator;

/// <summary>Sends a read again when its connection fails, which is what a connection left unused for long does as it is first used.</summary>
/// <param name="inner">Sends the requests.</param>
/// <param name="attempts">How many times a request is sent at most.</param>
/// <param name="delay">How long to wait before the second attempt, and twice as long before a third.</param>
internal sealed class RetryHandler(HttpMessageHandler inner, int attempts, TimeSpan delay) : DelegatingHandler(inner)
{
    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Only reads, which can be sent twice without doing anything twice.
        int allowed = request.Method == HttpMethod.Get || request.Method == HttpMethod.Head ? attempts : 1;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await base.SendAsync(request, cancellationToken);
            }
            catch (HttpRequestException) when (attempt < allowed && !cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(delay * (1 << (attempt - 1)), cancellationToken);
            }
        }
    }
}
