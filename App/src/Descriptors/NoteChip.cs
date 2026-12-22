namespace Markwardt.SteamCurator;

/// <summary>One thing a note was understood to say.</summary>
/// <param name="Name">The descriptor's name.</param>
/// <param name="IsLiked">Whether it is liked.</param>
internal sealed record NoteChip(string Name, bool IsLiked)
{
    /// <summary>Gets how it is shown.</summary>
    public string Text => IsLiked ? $"+ {Name}" : $"- {Name}";
}
