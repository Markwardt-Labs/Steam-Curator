namespace Markwardt.SteamCurator;

/// <summary>The choice of when listed games may have been released.</summary>
internal interface IReleaseFilter : IChoiceFilter<ReleaseWindow>
{
    /// <summary>Gets or sets the earliest date picked. Picking one unchooses the period.</summary>
    DateTime? From { get; set; }

    /// <summary>Gets or sets the latest date picked. Picking one unchooses the period.</summary>
    DateTime? To { get; set; }
}

/// <inheritdoc cref="IReleaseFilter" />
internal sealed class ReleaseFilter : ChoiceFilter<ReleaseWindow>, IReleaseFilter
{
    /// <summary>Initializes a new instance of the <see cref="ReleaseFilter"/> class.</summary>
    /// <param name="offersUpcoming">Whether there is a shortcut for games yet to be released.</param>
    public ReleaseFilter(bool offersUpcoming = true)
        : base(new())
    {
        OfferPeriod("This Year", ReleasePeriod.ThisYear);
        OfferPeriod("This Month", ReleasePeriod.ThisMonth);
        OfferPeriod("This Week", ReleasePeriod.ThisWeek);
        if (offersUpcoming)
        {
            OfferPeriod("Upcoming", ReleasePeriod.Upcoming);
        }
    }

    /// <inheritdoc />
    public DateTime? From
    {
        get => Value.From?.ToDateTime(TimeOnly.MinValue);
        set
        {
            DateOnly? date = Date(value);
            if (date != Value.From)
            {
                Enter(Value with { Period = null, From = date });
            }
        }
    }

    /// <inheritdoc />
    public DateTime? To
    {
        get => Value.To?.ToDateTime(TimeOnly.MinValue);
        set
        {
            DateOnly? date = Date(value);
            if (date != Value.To)
            {
                Enter(Value with { Period = null, To = date });
            }
        }
    }

    /// <inheritdoc />
    public override string Summary => Value switch
    {
        { Period: ReleasePeriod.ThisYear } => "This Year",
        { Period: ReleasePeriod.ThisMonth } => "This Month",
        { Period: ReleasePeriod.ThisWeek } => "This Week",
        { Period: ReleasePeriod.Upcoming } => "Upcoming",
        { From: DateOnly from, To: DateOnly to } => $"{Format(from)} To {Format(to)}",
        { From: DateOnly from } => $"Since {Format(from)}",
        { To: DateOnly to } => $"Until {Format(to)}",
        _ => string.Empty
    };

    private void OfferPeriod(string label, ReleasePeriod period)
    {
        ReleaseWindow only = new() { Period = period };
        Offer(label, x => x == only, x => x == only ? new() : only);
    }

    private DateOnly? Date(DateTime? picked)
        => picked is DateTime date ? DateOnly.FromDateTime(date) : null;

    private string Format(DateOnly date)
        => date.ToString("d", CultureInfo.CurrentCulture);
}
