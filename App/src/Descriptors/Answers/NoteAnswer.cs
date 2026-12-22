namespace Markwardt.SteamCurator;

/// <summary>The AI's answer to being asked about a note.</summary>
internal sealed record NoteAnswer
{
    /// <summary>Gets what the note says.</summary>
    public ProposedMark[]? Marks { get; init; }
}
