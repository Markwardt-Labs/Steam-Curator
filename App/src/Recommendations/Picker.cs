namespace Markwardt.SteamCurator;

/// <summary>A list of things the user picks by searching for them by name.</summary>
internal interface IPicker : INotifyPropertyChanged
{
    /// <summary>Gets what the search box asks for.</summary>
    string Placeholder { get; }

    /// <summary>Gets what is picked.</summary>
    IReadOnlyList<IPickedItem> Items { get; }

    /// <summary>Gets whether anything is picked.</summary>
    bool HasItems { get; }

    /// <summary>Gets or sets the text searched for.</summary>
    string Search { get; set; }

    /// <summary>Gets what <see cref="Search"/> found, to pick.</summary>
    IReadOnlyList<IPickerMatch> Matches { get; }
}

/// <inheritdoc />
/// <typeparam name="T">What is picked, as a seed keeps it.</typeparam>
internal interface IPicker<T> : IPicker
{
    /// <summary>Gets what is picked, as a seed keeps it.</summary>
    IReadOnlyList<T> Picked { get; }

    /// <summary>Picks a thing, telling of it as the user's doing.</summary>
    /// <param name="choice">The thing.</param>
    void Add(T choice);

    /// <summary>Drops a thing if it is picked, without telling of it as the user's doing.</summary>
    /// <param name="id">Its number.</param>
    void Drop(uint id);

    /// <summary>Replaces what is picked and clears the search, without telling of it as the user's doing.</summary>
    /// <param name="choices">What is picked.</param>
    void Set(IReadOnlyList<T> choices);
}

/// <inheritdoc cref="IPicker{T}" />
/// <typeparam name="T">What is picked.</typeparam>
internal sealed partial class Picker<T> : ObservableObject, IPicker<T>
{
    private readonly Func<string, int, IReadOnlyList<T>> find;
    private readonly Func<T, uint> identify;
    private readonly Func<T, string> name;
    private readonly Action<T> added;
    private readonly Action forgotten;
    private readonly int matchLimit = 8;
    private readonly List<T> picked = [];

    /// <summary>Initializes a new instance of the <see cref="Picker{T}"/> class.</summary>
    /// <param name="placeholder">What the search box asks for.</param>
    /// <param name="find">Finds things by a text their names contain, no more than a given number of them.</param>
    /// <param name="identify">Gets the number that tells a thing from the others.</param>
    /// <param name="name">Gets what a thing is listed by.</param>
    /// <param name="added">Told of each thing the user picks.</param>
    /// <param name="forgotten">Told when the user takes a thing back out.</param>
    public Picker(string placeholder, Func<string, int, IReadOnlyList<T>> find, Func<T, uint> identify, Func<T, string> name, Action<T> added, Action forgotten)
    {
        Placeholder = placeholder;
        this.find = find;
        this.identify = identify;
        this.name = name;
        this.added = added;
        this.forgotten = forgotten;
    }

    /// <inheritdoc />
    public string Placeholder { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<IPickedItem> Items { get; private set; } = [];

    /// <inheritdoc />
    public bool HasItems => picked.Count > 0;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<IPickerMatch> Matches { get; private set; } = [];

    /// <inheritdoc />
    public IReadOnlyList<T> Picked => [.. picked];

    /// <inheritdoc />
    public void Add(T choice)
    {
        if (picked.Any(x => identify(x) == identify(choice)))
        {
            return;
        }

        picked.Add(choice);
        Refresh();
        added(choice);
    }

    /// <inheritdoc />
    public void Drop(uint id)
    {
        if (picked.RemoveAll(x => identify(x) == id) > 0)
        {
            Refresh();
        }
    }

    /// <inheritdoc />
    public void Set(IReadOnlyList<T> choices)
    {
        picked.Clear();
        picked.AddRange(choices.DistinctBy(identify));
        Search = string.Empty;
        Refresh();
    }

    partial void OnSearchChanged(string value)
        => FindMatches();

    private void Forget(uint id)
    {
        Drop(id);
        forgotten();
    }

    private void Refresh()
    {
        Items = [.. picked.Select(x => new PickedItem(identify(x), name(x), () => Forget(identify(x))))];
        OnPropertyChanged(nameof(HasItems));
        FindMatches();
    }

    private void FindMatches()
    {
        string term = Search.Trim();
        Matches = term.Length == 0
            ? []
            : [.. find(term, matchLimit).Select(x => new PickerMatch(identify(x), name(x), picked.Any(y => identify(y) == identify(x)), () => Add(x)))];
    }
}
