namespace Markwardt.SteamCurator;

/// <summary>When a game may have been released: either a moving period, or between two dates.</summary>
internal sealed record ReleaseWindow
{
    /// <summary>Gets the period, or null if dates are used instead.</summary>
    public ReleasePeriod? Period { get; init; }

    /// <summary>Gets the earliest release date allowed when there is no period, or null for no limit.</summary>
    public DateOnly? From { get; init; }

    /// <summary>Gets the latest release date allowed when there is no period, or null for no limit.</summary>
    public DateOnly? To { get; init; }

    /// <summary>Gets whether every game passes.</summary>
    public bool IsEmpty => Period is null && From is null && To is null;

    /// <summary>Gets the earliest release date that passes.</summary>
    /// <param name="today">The present date.</param>
    /// <returns>The date, or null if there is no earliest one.</returns>
    public DateOnly? Start(DateOnly today)
        => Period switch
        {
            ReleasePeriod.ThisYear => new DateOnly(today.Year, 1, 1),
            ReleasePeriod.ThisMonth => new DateOnly(today.Year, today.Month, 1),
            ReleasePeriod.ThisWeek => today.AddDays(-(((int)today.DayOfWeek - (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek + 7) % 7)),
            ReleasePeriod.Upcoming => null,
            _ => From
        };

    /// <summary>Tells whether a game passes. All but the upcoming period only pass released games.</summary>
    /// <param name="game">What the store says about the game, or null if nothing is known.</param>
    /// <param name="today">The present date.</param>
    /// <returns>Whether it passes. A game of unknown release only passes an empty window.</returns>
    public bool Contains(StoreGame? game, DateOnly today)
    {
        if (IsEmpty)
        {
            return true;
        }

        if (Period == ReleasePeriod.Upcoming)
        {
            return game is { IsComingSoon: true };
        }

        if (game is not { IsComingSoon: false, ReleaseDate: DateTimeOffset released })
        {
            return false;
        }

        DateOnly date = DateOnly.FromDateTime(released.LocalDateTime);
        return (Start(today) is not DateOnly start || date >= start) && (Period is not null || To is not DateOnly end || date <= end);
    }

    /// <summary>Gets the order in which searching the store finds passing games soonest.</summary>
    /// <param name="today">The present date.</param>
    /// <returns>The order.</returns>
    public StoreSearchOrder SearchOrder(DateOnly today)
    {
        if (Period == ReleasePeriod.Upcoming)
        {
            return StoreSearchOrder.Upcoming;
        }

        // Newest first only helps while the window starts recently: further back, too many releases come before it.
        int recentDays = 90;
        return Start(today) is DateOnly start && today.DayNumber - start.DayNumber is int age && age >= 0 && age <= recentDays
            ? StoreSearchOrder.Newest
            : StoreSearchOrder.Rating;
    }
}
