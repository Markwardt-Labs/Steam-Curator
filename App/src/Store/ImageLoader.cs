namespace Markwardt.SteamCurator;

/// <summary>Downloads pictures.</summary>
internal interface IImageLoader
{
    /// <summary>Downloads and decodes a picture.</summary>
    /// <param name="url">Its address.</param>
    /// <param name="cancellation">Abandons the download.</param>
    /// <returns>The picture, or null if it could not be had.</returns>
    Task<Bitmap?> Load(string url, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="http">Sends the requests.</param>
internal sealed class ImageLoader(HttpClient http) : IImageLoader
{
    /// <inheritdoc />
    public async Task<Bitmap?> Load(string url, CancellationToken cancellation = default)
    {
        try
        {
            using MemoryStream data = new(await http.GetByteArrayAsync(url, cancellation));
            return new Bitmap(data);
        }
        catch (Exception) when (!cancellation.IsCancellationRequested)
        {
            // A missing picture only leaves a gap on the screen.
            return null;
        }
    }
}
