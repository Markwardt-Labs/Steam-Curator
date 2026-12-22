namespace Markwardt.SteamCurator;

/// <summary>How the user has set the describing of games.</summary>
internal sealed record DescribingSettings
{
    /// <summary>Gets the AI tool that describes games.</summary>
    public PromptProvider Provider { get; init; } = PromptProvider.Claude;

    /// <summary>Gets whether games may be described, which spends the user's subscription, so it starts off.</summary>
    public bool IsAllowed { get; init; }
}
