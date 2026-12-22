namespace Markwardt.SteamCurator;

/// <summary>Words a number of bytes.</summary>
internal static class ByteCountExtensions
{
    extension(long bytes)
    {
        /// <summary>Gets the size formatted for display, such as <c>9.6 GB</c>, or empty if there is none.</summary>
        public string SizeText
        {
            get
            {
                if (bytes <= 0)
                {
                    return string.Empty;
                }

                string[] units = ["B", "KB", "MB", "GB", "TB"];
                double size = bytes;
                int unit = 0;
                while (size >= 1024 && unit < units.Length - 1)
                {
                    size /= 1024;
                    unit++;
                }

                // Whole numbers where there is no use in more digits than three.
                return string.Create(CultureInfo.InvariantCulture, $"{(size < 10 && unit > 0 ? size.ToString("0.0", CultureInfo.InvariantCulture) : size.ToString("0", CultureInfo.InvariantCulture))} {units[unit]}");
            }
        }
    }
}
