namespace Markwardt.SteamCurator;

/// <summary>The choice of the percentage off that listed games may be on sale at. A game not on sale is none off.</summary>
internal sealed class DiscountFilter : RangeFilter
{
    /// <summary>Initializes a new instance of the <see cref="DiscountFilter"/> class.</summary>
    public DiscountFilter()
    {
        foreach (int percent in new[] { 20, 40, 60, 80 })
        {
            OfferMinimum($"{percent}%+", percent);
        }
    }

    /// <inheritdoc />
    protected override string Unit => "%";

    /// <inheritdoc />
    protected override bool IsUsable(decimal value)
        => value is >= 0 and <= 100 && value == decimal.Truncate(value);

    /// <inheritdoc />
    protected override string Format(decimal value)
        => string.Create(CultureInfo.CurrentCulture, $"{value:0}%");
}
