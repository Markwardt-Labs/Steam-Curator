namespace Markwardt.SteamCurator;

/// <summary>What the store says about a game that lists need.</summary>
internal sealed record StoreGame
{
    /// <summary>Gets the Steam application id.</summary>
    public required uint AppId { get; init; }

    /// <summary>Gets the game's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the ids of the game's tags, most relevant first.</summary>
    public IReadOnlyList<int> TagIds { get; init; } = [];

    /// <summary>Gets how the game is played and whom it is for.</summary>
    public GameTraits Traits { get; init; }

    /// <summary>Gets the percentage of user reviews that are positive, or null if there are none.</summary>
    public int? ReviewPercent { get; init; }

    /// <summary>Gets the number of user reviews.</summary>
    public int ReviewCount { get; init; }

    /// <summary>Gets Steam's wording for the reviews, such as "Very Positive".</summary>
    public string? ReviewLabel { get; init; }

    /// <summary>
    /// Gets what the game costs now, in the currency of the country it was read for. Zero for a free game, and null
    /// when the store names no price.
    /// </summary>
    public decimal? Price { get; init; }

    /// <summary>Gets the price as the store words it, such as "$7.49" or "Free", or null when the store names none.</summary>
    public string? PriceText { get; init; }

    /// <summary>Gets the price before the discount, as the store words it, or null when the game is not discounted.</summary>
    public string? OriginalPriceText { get; init; }

    /// <summary>Gets the size of the discount in percent, or zero when the game is not discounted.</summary>
    public int DiscountPercent { get; init; }

    /// <summary>Gets whether the game is discounted, with the price it was and the price it is.</summary>
    public bool IsDiscounted => DiscountPercent > 0 && OriginalPriceText is not null;

    /// <summary>Gets the percentage off the game is on sale at, none for a game that is not on sale.</summary>
    public int Discount => IsDiscounted ? DiscountPercent : 0;

    /// <summary>Gets when the game was or is to be released, or null if the store does not say.</summary>
    public DateTimeOffset? ReleaseDate { get; init; }

    /// <summary>Gets whether the game is yet to be released.</summary>
    public bool IsComingSoon { get; init; }

    /// <summary>
    /// Gets the value games are ranked by: the lower bound of the 95% Wilson interval of the positive share, so that a
    /// few perfect reviews do not outrank thousands of nearly perfect ones. Unreviewed games rank below all others.
    /// </summary>
    public double RatingScore
    {
        get
        {
            if (ReviewPercent is not int percent || ReviewCount <= 0)
            {
                return -1;
            }

            double positive = percent / 100.0;
            double spread = 1.96 * 1.96 / ReviewCount;
            double margin = 1.96 * Math.Sqrt((positive * (1 - positive) / ReviewCount) + (spread / (4 * ReviewCount)));
            return (positive + (spread / 2) - margin) / (1 + spread);
        }
    }

    /// <summary>Gets the rating formatted for display.</summary>
    public string RatingText => ReviewPercent is int percent && ReviewCount > 0
        ? string.Create(CultureInfo.InvariantCulture, $"{percent}% of {ReviewCount:N0}")
        : "No reviews";

    /// <summary>Tells whether the store said the same, comparing the tags one by one, so that reading it again is not a change.</summary>
    /// <param name="other">What it said before.</param>
    /// <returns>Whether nothing differs.</returns>
    public bool Equals(StoreGame? other)
        => other is not null && AppId == other.AppId && Name == other.Name && TagIds.SequenceEqual(other.TagIds) && Traits == other.Traits
            && ReviewPercent == other.ReviewPercent && ReviewCount == other.ReviewCount && ReviewLabel == other.ReviewLabel && Price == other.Price
            && PriceText == other.PriceText && OriginalPriceText == other.OriginalPriceText && DiscountPercent == other.DiscountPercent
            && ReleaseDate == other.ReleaseDate && IsComingSoon == other.IsComingSoon;

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(AppId, Name, ReviewPercent, ReviewCount, Price, ReleaseDate, DiscountPercent);
}
