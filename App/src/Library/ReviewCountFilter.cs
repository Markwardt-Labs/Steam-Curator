namespace Markwardt.SteamCurator;

/// <summary>The choice of the number of reviews that listed games may have.</summary>
internal sealed class ReviewCountFilter : RangeFilter
{
    /// <summary>Initializes a new instance of the <see cref="ReviewCountFilter"/> class.</summary>
    public ReviewCountFilter()
    {
        foreach (int count in new[] { 10, 100, 1000, 10000 })
        {
            OfferMinimum($"{Format(count)}+", count);
        }
    }

    /// <inheritdoc />
    protected override string Unit => "reviews";

    /// <inheritdoc />
    protected override bool IsUsable(decimal value)
        => value >= 0;

    /// <inheritdoc />
    protected override string Format(decimal value)
        => value >= 1000 && value % 100 == 0
            ? string.Create(CultureInfo.CurrentCulture, $"{value / 1000:0.#}k")
            : string.Create(CultureInfo.CurrentCulture, $"{value:0}");

    /// <inheritdoc />
    protected override decimal? Parse(string text)
    {
        string trimmed = text.Trim();
        bool isThousands = trimmed.EndsWith('k') || trimmed.EndsWith('K');
        decimal? number = base.Parse(isThousands ? trimmed[..^1] : trimmed);
        decimal? count = isThousands ? number * 1000 : number;
        return count is decimal whole && whole == decimal.Truncate(whole) ? whole : null;
    }
}
