namespace Markwardt.SteamCurator;

/// <summary>A game in the signed in account's library: one it owns or one shared with it.</summary>
internal sealed record OwnedGame
{
    /// <summary>Gets the Steam application id.</summary>
    public required uint AppId { get; init; }

    /// <summary>Gets the game's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets whether the game is only shared with the account, through its Steam Family.</summary>
    public bool IsShared { get; init; }

    /// <summary>Gets the total time the account has played the game.</summary>
    public TimeSpan Playtime { get; init; }

    /// <summary>Gets when the game was last played, or null if Steam has no record.</summary>
    public DateTimeOffset? LastPlayed { get; init; }

    /// <summary>Gets the playtime formatted for display.</summary>
    public string PlaytimeText => Playtime.TotalMinutes switch
    {
        <= 0 => "Not played",
        < 60 => string.Create(CultureInfo.InvariantCulture, $"{Playtime.TotalMinutes:0} min"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{Playtime.TotalHours:0.0} h")
    };

    /// <summary>Gets the hours played to the nearest hour, or to the nearest thousand with a k from a thousand up, or null if the game has not been played.</summary>
    public string? HoursText
    {
        get
        {
            if (Playtime <= TimeSpan.Zero)
            {
                return null;
            }

            double hours = Math.Max(1, Math.Round(Playtime.TotalHours, MidpointRounding.AwayFromZero));
            return hours < 1000
                ? hours.ToString("0", CultureInfo.InvariantCulture)
                : string.Create(CultureInfo.InvariantCulture, $"{Math.Round(hours / 1000, MidpointRounding.AwayFromZero):0}k");
        }
    }

    /// <summary>Gets the last played date formatted for display.</summary>
    public string LastPlayedText => LastPlayed?.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "-";
}
