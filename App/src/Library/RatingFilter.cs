namespace Markwardt.SteamCurator;

/// <summary>The choice of the percentage of positive reviews that listed games may have.</summary>
internal sealed class RatingFilter : RangeFilter
{
    /// <summary>Initializes a new instance of the <see cref="RatingFilter"/> class.</summary>
    public RatingFilter()
    {
        foreach (int percent in new[] { 60, 70, 80, 90 })
        {
            OfferMinimum($"{percent}%+", percent);
        }
    }

    /// <inheritdoc />
    protected override string Unit => "%";

    /// <inheritdoc />
    protected override bool IsUsable(decimal value)
        => value <= 100 && value == decimal.Truncate(value);

    /// <inheritdoc />
    protected override string Format(decimal value)
        => string.Create(CultureInfo.CurrentCulture, $"{value:0}%");
}
