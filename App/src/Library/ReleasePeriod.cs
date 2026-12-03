namespace Markwardt.SteamCurator;

/// <summary>A span of release dates that moves along with the calendar.</summary>
internal enum ReleasePeriod
{
    /// <summary>Released since the start of the year.</summary>
    ThisYear = 1,

    /// <summary>Released since the start of the month.</summary>
    ThisMonth = 2,

    /// <summary>Released since the start of the week.</summary>
    ThisWeek = 3,

    /// <summary>Not released yet.</summary>
    Upcoming = 4
}
