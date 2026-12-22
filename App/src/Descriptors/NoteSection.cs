namespace Markwardt.SteamCurator;

/// <summary>The list of what the user liked, or of what they disliked, about a game.</summary>
internal interface INoteSection
{
    /// <summary>Raised when an aspect is written in or deleted.</summary>
    event Action? Changed;

    /// <summary>Gets what the section is of.</summary>
    string Heading { get; }

    /// <summary>Gets the aspects, of which there is always at least one to write in.</summary>
    ReadOnlyObservableCollection<INoteAspect> Aspects { get; }

    /// <summary>Gets what is kept of the section: a line for each aspect that says something.</summary>
    string Text { get; }

    /// <summary>Makes room for another aspect, using an empty one already there rather than putting another beside it.</summary>
    /// <param name="after">The aspect to follow, or null to add at the end.</param>
    /// <returns>The aspect to write in now.</returns>
    INoteAspect Add(INoteAspect? after = null);

    /// <summary>Deletes an aspect.</summary>
    /// <param name="aspect">The aspect.</param>
    /// <returns>The aspect to write in now, which is the one before it where there is one.</returns>
    INoteAspect Remove(INoteAspect aspect);
}

/// <inheritdoc cref="INoteSection" />
internal sealed class NoteSection : INoteSection
{
    private readonly ObservableCollection<INoteAspect> aspects = [];

    /// <summary>Initializes a new instance of the <see cref="NoteSection"/> class.</summary>
    /// <param name="heading">What the section is of.</param>
    /// <param name="saved">What is kept of it, a line for each aspect.</param>
    public NoteSection(string heading, string saved)
    {
        Heading = heading;
        Aspects = new(aspects);
        foreach (string line in saved.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            Insert(aspects.Count, line);
        }

        if (aspects.Count == 0)
        {
            Insert(0, string.Empty);
        }
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public string Heading { get; }

    /// <inheritdoc />
    public ReadOnlyObservableCollection<INoteAspect> Aspects { get; }

    /// <inheritdoc />
    public string Text => string.Join('\n', aspects.Where(x => !IsBlank(x)).Select(x => x.Text.ReplaceLineEndings(" ").Trim()));

    /// <inheritdoc />
    public INoteAspect Add(INoteAspect? after = null)
    {
        if (after is not null && IsBlank(after))
        {
            return after;
        }

        int index = after is null ? aspects.Count : aspects.IndexOf(after) + 1;
        INoteAspect? there = index < aspects.Count ? aspects[index] : after is null ? aspects[^1] : null;
        return there is not null && IsBlank(there) ? there : Insert(index, string.Empty);
    }

    /// <inheritdoc />
    public INoteAspect Remove(INoteAspect aspect)
    {
        int index = aspects.IndexOf(aspect);
        aspect.PropertyChanged -= OnWritten;
        aspects.RemoveAt(index);
        if (aspects.Count == 0)
        {
            Insert(0, string.Empty);
        }

        Changed?.Invoke();
        return aspects[Math.Max(0, index - 1)];
    }

    private INoteAspect Insert(int index, string text)
    {
        NoteAspect aspect = new() { Text = text };
        aspect.PropertyChanged += OnWritten;
        aspects.Insert(index, aspect);
        return aspect;
    }

    private bool IsBlank(INoteAspect aspect)
        => string.IsNullOrWhiteSpace(aspect.Text);

    private void OnWritten(object? sender, PropertyChangedEventArgs args)
        => Changed?.Invoke();
}
