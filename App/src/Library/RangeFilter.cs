namespace Markwardt.SteamCurator;

/// <summary>The choice of the lowest and highest number that listed games may have, as the user types them.</summary>
internal interface IRangeFilter : IChoiceFilter<NumberRange>
{
    /// <summary>Gets or sets what is typed as the lowest number.</summary>
    string MinimumText { get; set; }

    /// <summary>Gets or sets what is typed as the highest number.</summary>
    string MaximumText { get; set; }

    /// <summary>Gets whether <see cref="MinimumText"/> is not a usable number, and so is not filtered by.</summary>
    bool IsMinimumInvalid { get; }

    /// <summary>Gets whether <see cref="MaximumText"/> is not a usable number, and so is not filtered by.</summary>
    bool IsMaximumInvalid { get; }
}

/// <inheritdoc cref="IRangeFilter" />
internal abstract class RangeFilter : ChoiceFilter<NumberRange>, IRangeFilter
{
    private string minimumText = string.Empty;
    private string maximumText = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="RangeFilter"/> class.</summary>
    protected RangeFilter()
        : base(new())
    {
    }

    /// <inheritdoc />
    public string MinimumText
    {
        get => minimumText;
        set
        {
            if ((value ?? string.Empty) != minimumText)
            {
                minimumText = value ?? string.Empty;
                Enter(Value with { Minimum = Parse(minimumText) });
            }
        }
    }

    /// <inheritdoc />
    public string MaximumText
    {
        get => maximumText;
        set
        {
            if ((value ?? string.Empty) != maximumText)
            {
                maximumText = value ?? string.Empty;
                Enter(Value with { Maximum = Parse(maximumText) });
            }
        }
    }

    /// <inheritdoc />
    public bool IsMinimumInvalid => !string.IsNullOrWhiteSpace(minimumText) && Parse(minimumText) is null;

    /// <inheritdoc />
    public bool IsMaximumInvalid => !string.IsNullOrWhiteSpace(maximumText) && Parse(maximumText) is null;

    /// <inheritdoc />
    public override string Summary => (Value.Minimum, Value.Maximum) switch
    {
        (null, null) => string.Empty,
        (decimal low, null) => $"{Format(low)} And Up",
        (null, decimal high) => $"Up To {Format(high)}",
        (decimal low, decimal high) => low == high ? Format(low) : $"{Format(low)} To {Format(high)}"
    };

    /// <summary>Gets the unit that may be typed along with a number.</summary>
    protected abstract string Unit { get; }

    /// <summary>Tells whether a number is one games can have.</summary>
    /// <param name="value">The number.</param>
    /// <returns>Whether it can be filtered by.</returns>
    protected abstract bool IsUsable(decimal value);

    /// <summary>Writes a number with its unit.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The text.</returns>
    protected abstract string Format(decimal value);

    /// <summary>Offers a shortcut that sets the lowest number, dropping a highest one that would leave nothing.</summary>
    /// <param name="label">The text of its button.</param>
    /// <param name="low">The number.</param>
    protected void OfferMinimum(string label, decimal low)
        => Offer(
            label,
            x => x.Minimum == low,
            x => x.Minimum == low ? x with { Minimum = null } : new() { Minimum = low, Maximum = x.Maximum > low ? x.Maximum : null });

    /// <summary>Offers a shortcut that sets the highest number, dropping a lowest one that would leave nothing.</summary>
    /// <param name="label">The text of its button.</param>
    /// <param name="high">The number.</param>
    protected void OfferMaximum(string label, decimal high)
        => Offer(
            label,
            x => x.Maximum == high,
            x => x.Maximum == high ? x with { Maximum = null } : new() { Minimum = x.Minimum < high ? x.Minimum : null, Maximum = high });

    /// <inheritdoc />
    protected override void OnChosen()
    {
        minimumText = Value.Minimum?.ToString("0.##", CultureInfo.CurrentCulture) ?? string.Empty;
        maximumText = Value.Maximum?.ToString("0.##", CultureInfo.CurrentCulture) ?? string.Empty;
    }

    /// <summary>Reads a number typed with its unit.</summary>
    /// <param name="text">What was typed.</param>
    /// <returns>The number, or null if it is not one that can be filtered by.</returns>
    // Thousands separators are not accepted, so that a decimal comma typed where a point is meant is not read as one.
    protected virtual decimal? Parse(string text)
        => decimal.TryParse(
            text.Replace(Unit, string.Empty),
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
            CultureInfo.CurrentCulture,
            out decimal value) && IsUsable(value)
            ? value
            : null;
}
