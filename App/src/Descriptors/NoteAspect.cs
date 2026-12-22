namespace Markwardt.SteamCurator;

/// <summary>One thing the user liked or disliked about a game, as they write it.</summary>
internal interface INoteAspect : INotifyPropertyChanged
{
    /// <summary>Gets or sets what it says.</summary>
    string Text { get; set; }
}

/// <inheritdoc cref="INoteAspect" />
internal sealed partial class NoteAspect : ObservableObject, INoteAspect
{
    /// <inheritdoc />
    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;
}
