namespace Markwardt.SteamCurator;

/// <summary>Tells how much the user's notes like or dislike each descriptor, which ranking and the lists of descriptors go by.</summary>
internal interface INotePreference
{
    /// <summary>Gets the most the notes speak of one descriptor, either way, however many games say it.</summary>
    double Most { get; }

    /// <summary>
    /// Weighs what the notes say of each descriptor. Each game that says it adds to it, a liked thing the more the higher the
    /// game was appraised, and a disliked one the more the lower.
    /// </summary>
    /// <param name="tree">The descriptors there are.</param>
    /// <param name="notes">What the user wrote.</param>
    /// <param name="appraised">Tells the appraisal of a game, or null for none.</param>
    /// <returns>
    /// Above zero for what is liked and below for what is disliked, up to <see cref="Most"/> either way, leaving out what the
    /// notes say nothing of or as much for as against.
    /// </returns>
    IReadOnlyDictionary<int, double> Weigh(DescriptorTree tree, IEnumerable<GameNote> notes, Func<uint, Appraisal?> appraised);

    /// <summary>Puts what <see cref="Weigh"/> gives on a scale of -100 to 100.</summary>
    /// <param name="tree">The descriptors there are.</param>
    /// <param name="notes">What the user wrote.</param>
    /// <param name="appraised">Tells the appraisal of a game, or null for none.</param>
    /// <returns>The scores, leaving out those that are zero.</returns>
    IReadOnlyDictionary<int, int> Score(DescriptorTree tree, IEnumerable<GameNote> notes, Func<uint, Appraisal?> appraised);

    /// <summary>Tells how much something said to be liked of a game counts.</summary>
    /// <param name="appraisal">The appraisal of the game, or null for none.</param>
    /// <returns>The weight, one for a game merely liked.</returns>
    double Liked(Appraisal? appraisal);
}

/// <inheritdoc />
internal sealed class NotePreference : INotePreference
{
    /// <inheritdoc />
    public double Most { get; } = 3;

    /// <inheritdoc />
    public IReadOnlyDictionary<int, double> Weigh(DescriptorTree tree, IEnumerable<GameNote> notes, Func<uint, Appraisal?> appraised)
    {
        HashSet<int> known = [.. tree.Descriptors.Select(x => x.Id)];
        return notes.SelectMany(note => note.Marks.Distinct().Select(mark =>
                (mark.DescriptorId, Said: mark.IsLiked ? Liked(appraised(note.AppId)) : -Disliked(appraised(note.AppId)))))
            .Where(x => known.Contains(x.DescriptorId))
            .GroupBy(x => x.DescriptorId)
            .Select(x => (Id: x.Key, Net: x.Sum(mark => mark.Said)))
            .Where(x => x.Net != 0)
            .ToDictionary(x => x.Id, x => Math.Clamp(x.Net / 2, -Most, Most));
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<int, int> Score(DescriptorTree tree, IEnumerable<GameNote> notes, Func<uint, Appraisal?> appraised)
        => Weigh(tree, notes, appraised).ToDictionary(x => x.Key, x => (int)Math.Round(x.Value * 100 / Most, MidpointRounding.AwayFromZero));

    /// <inheritdoc />
    public double Liked(Appraisal? appraisal)
        => appraisal switch
        {
            Appraisal.Favorite => 2,
            Appraisal.Love => 1.5,
            Appraisal.Dislike => 0.75,
            Appraisal.Hate => 0.5,
            _ => 1
        };

    private double Disliked(Appraisal? appraisal)
        => appraisal switch
        {
            Appraisal.Hate => 2,
            Appraisal.Dislike => 1.5,
            Appraisal.Love => 0.75,
            Appraisal.Favorite => 0.5,
            _ => 1
        };
}
