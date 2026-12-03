namespace Markwardt.SteamCurator;

/// <summary>Downloads pictures.</summary>
internal interface IImageLoader
{
    /// <summary>Downloads and decodes a picture.</summary>
    /// <param name="url">Its address.</param>
    /// <param name="cancellation">Abandons the download.</param>
    /// <returns>The picture, or null if it could not be had.</returns>
    Task<Bitmap?> Load(string url, CancellationToken cancellation = default);

    /// <summary>Downloads a picture and decodes it at a reduced size, to save memory when many are shown.</summary>
    /// <param name="url">Its address.</param>
    /// <param name="width">The width to decode at.</param>
    /// <param name="cancellation">Abandons the download.</param>
    /// <returns>The picture, or null if it could not be had.</returns>
    Task<Bitmap?> LoadThumbnail(string url, int width, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="http">Sends the requests.</param>
internal sealed class ImageLoader(HttpClient http) : IImageLoader
{
    // A grid asks for many pictures at once.
    private readonly SemaphoreSlim downloads = new(6, 6);

    /// <inheritdoc />
    public Task<Bitmap?> Load(string url, CancellationToken cancellation = default)
        => Fetch(url, data => new Bitmap(data), cancellation);

    /// <inheritdoc />
    public Task<Bitmap?> LoadThumbnail(string url, int width, CancellationToken cancellation = default)
        => Fetch(url, data => Bitmap.DecodeToWidth(data, width), cancellation);

    private async Task<Bitmap?> Fetch(string url, Func<Stream, Bitmap> decode, CancellationToken cancellation = default)
    {
        await downloads.WaitAsync(cancellation);
        try
        {
            // Not resumed on the caller's thread, so that decoding does not hold up the window.
            using MemoryStream data = new(await http.GetByteArrayAsync(url, cancellation).ConfigureAwait(false));
            return decode(data);
        }
        catch (Exception) when (!cancellation.IsCancellationRequested)
        {
            // A missing picture only leaves a gap on the screen.
            return null;
        }
        finally
        {
            downloads.Release();
        }
    }
}
