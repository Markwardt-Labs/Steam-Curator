namespace Markwardt.SteamCurator;

/// <summary>The choice of the price that listed games may have, in the currency the store charges the account in.</summary>
internal sealed class PriceFilter : RangeFilter
{
    /// <summary>Initializes a new instance of the <see cref="PriceFilter"/> class.</summary>
    public PriceFilter()
    {
        int[] prices = [10, 20, 40, 60];
        foreach (int price in prices)
        {
            OfferMaximum($"Under ${price}", price);
        }

        foreach (int price in prices)
        {
            OfferMinimum($"Over ${price}", price);
        }
    }

    /// <inheritdoc />
    protected override string Unit => "$";

    /// <inheritdoc />
    protected override bool IsUsable(decimal value)
        => true;

    /// <inheritdoc />
    protected override string Format(decimal value)
        => "$" + value.ToString(value == decimal.Truncate(value) ? "0" : "0.00", CultureInfo.CurrentCulture);
}
