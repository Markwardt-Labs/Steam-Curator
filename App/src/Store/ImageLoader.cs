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
/// <param name="cache">Keeps the pictures, so that each is downloaded once, or null to keep none.</param>
internal sealed class ImageLoader(HttpClient http, IPictureCache? cache = null) : IImageLoader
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
        // Taken now, so that a picture is never kept for an account that has since taken this one's place.
        string? account = cache?.Account;
        try
        {
            // Nothing is resumed on the caller's thread, so that decoding does not hold up the window.
            if (account is not null && await cache!.Load(account, url, cancellation).ConfigureAwait(false) is byte[] kept && Decode(kept, decode) is Bitmap saved)
            {
                return saved;
            }

            await downloads.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                byte[] data = await http.GetByteArrayAsync(url, cancellation).ConfigureAwait(false);
                using MemoryStream stream = new(data);
                Bitmap picture = decode(stream);
                if (account is not null)
                {
                    // Not canceled with the picture's loading: having been downloaded, it is worth keeping.
                    await cache!.Save(account, url, data, CancellationToken.None).ConfigureAwait(false);
                }

                return picture;
            }
            finally
            {
                downloads.Release();
            }
        }
        catch (Exception) when (!cancellation.IsCancellationRequested)
        {
            // A missing picture only leaves a gap on the screen.
            return null;
        }
    }

    // A kept picture that cannot be decoded is downloaded again.
    private Bitmap? Decode(byte[] data, Func<Stream, Bitmap> decode)
    {
        try
        {
            using MemoryStream stream = new(data);
            return decode(stream);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
