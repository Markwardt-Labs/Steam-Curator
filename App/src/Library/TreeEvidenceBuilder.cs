namespace Markwardt.SteamCurator;

/// <summary>Puts together what the AI is told of the user's games when it makes or changes the tree of descriptors.</summary>
internal interface ITreeEvidenceBuilder
{
    /// <summary>Tells of the user's games and the store tags their verdicts lean toward and away from.</summary>
    /// <param name="appraised">The appraised games.</param>
    /// <param name="dismissed">The dismissed and expelled games.</param>
    /// <param name="tracked">The tracked games.</param>
    /// <param name="tagName">Tells the name of a store tag, or null if it has none.</param>
    /// <param name="notes">What the user wrote of games.</param>
    /// <returns>What to tell.</returns>
    TreeEvidence Build(IReadOnlyList<IGameEntry> appraised, IReadOnlyList<IGameEntry> dismissed, IReadOnlyList<IGameEntry> tracked, Func<int, string?> tagName, IReadOnlyList<(string Name, Appraisal? Appraisal, string Liked, string Disliked)> notes);
}

/// <inheritdoc />
internal sealed class TreeEvidenceBuilder : ITreeEvidenceBuilder
{
    private readonly int appraisedLimit = 500;
    private readonly int otherLimit = 200;
    private readonly int tagsKept = 20;
    private readonly int likedTrends = 25;
    private readonly int dislikedTrends = 15;

    /// <inheritdoc />
    public TreeEvidence Build(IReadOnlyList<IGameEntry> appraised, IReadOnlyList<IGameEntry> dismissed, IReadOnlyList<IGameEntry> tracked, Func<int, string?> tagName, IReadOnlyList<(string Name, Appraisal? Appraisal, string Liked, string Disliked)> notes)
    {
        TasteProfile profile = new(appraised, dismissed, tracked);

        // Best first and each kind capped on its own, so that no kind crowds out another.
        List<(IGameEntry Entry, string Verdict, bool? IsWanted, int Strength)> judged =
        [
            .. appraised.OrderByDescending(x => x.Appraisal).Take(appraisedLimit)
                .Select(x => (x, x.Appraisal?.ToString() ?? "Unappraised", (bool?)(x.Appraisal >= Appraisal.Like), Firmness(x.Appraisal))),
            .. tracked.OrderByDescending(x => x.Tracking).Take(otherLimit)
                .Select(x => (x, x.Tracking.ToString()!, x.Tracking == Tracking.Backburner ? null : (bool?)true, 1)),
            .. dismissed.OrderByDescending(x => x.IsExpelled).Take(otherLimit)
                .Select(x => (x, x.IsExpelled ? "Expelled" : "Dismissed", (bool?)false, 1))
        ];
        List<(int TagId, bool IsLiked)> leaning =
        [
            .. profile.Strongest(true, likedTrends).Select(x => (x.TagId, true)),
            .. profile.Strongest(false, dislikedTrends).Select(x => (x.TagId, false))
        ];
        return new()
        {
            Trends = leaning
                .Where(x => tagName(x.TagId) is not null)
                .Select(x => (tagName(x.TagId)!, x.IsLiked,
                    judged.Count(game => game.IsWanted == true && (game.Entry.Info?.TagIds.Contains(x.TagId) ?? false)),
                    judged.Count(game => game.IsWanted == false && (game.Entry.Info?.TagIds.Contains(x.TagId) ?? false))))
                .ToList(),
            Games = judged
                .Select(x => new EvidenceGame
                {
                    AppId = x.Entry.AppId,
                    Name = x.Entry.Name,
                    Verdict = x.Verdict,
                    IsWanted = x.IsWanted,
                    Strength = x.Strength,
                    Tags = (x.Entry.Info?.TagIds ?? []).Select(tagName).OfType<string>().Take(tagsKept).ToList()
                })
                .ToList(),
            Notes = notes
        };
    }

    // The strongest verdicts either way say the most of what the user is after.
    private int Firmness(Appraisal? appraisal)
        => appraisal switch
        {
            Appraisal.Favorite => 3,
            Appraisal.Love or Appraisal.Hate => 2,
            _ => 1
        };
}
