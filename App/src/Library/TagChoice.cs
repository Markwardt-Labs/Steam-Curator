namespace Markwardt.SteamCurator;

/// <summary>A tag that the shown games can be required to have, or not to have.</summary>
internal interface ITagChoice : INotifyPropertyChanged
{
    /// <summary>Raised when the tag starts or stops being included or excluded.</summary>
    event Action? Changed;

    /// <summary>Gets the tag's id.</summary>
    int Id { get; }

    /// <summary>Gets the tag's name.</summary>
    string Name { get; }

    /// <summary>Gets whether games must have the tag.</summary>
    bool IsIncluded { get; }

    /// <summary>Gets whether games must not have the tag.</summary>
    bool IsExcluded { get; }

    /// <summary>Gets the command that toggles requiring the tag.</summary>
    IRelayCommand IncludeCommand { get; }

    /// <summary>Gets the command that toggles forbidding the tag.</summary>
    IRelayCommand ExcludeCommand { get; }

    /// <summary>Stops including or excluding the tag, without raising <see cref="Changed"/>.</summary>
    void Reset();
}

/// <inheritdoc cref="ITagChoice" />
internal sealed partial class TagChoice : ObservableObject, ITagChoice
{
    /// <summary>Initializes a new instance of the <see cref="TagChoice"/> class.</summary>
    /// <param name="tag">The tag.</param>
    public TagChoice(StoreTag tag)
    {
        Id = tag.Id;
        Name = tag.Name;
        IncludeCommand = new RelayCommand(() => Choose(!IsIncluded, false));
        ExcludeCommand = new RelayCommand(() => Choose(false, !IsExcluded));
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public int Id { get; }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsIncluded { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsExcluded { get; private set; }

    /// <inheritdoc />
    public IRelayCommand IncludeCommand { get; }

    /// <inheritdoc />
    public IRelayCommand ExcludeCommand { get; }

    /// <inheritdoc />
    public void Reset()
    {
        IsIncluded = false;
        IsExcluded = false;
    }

    private void Choose(bool include, bool exclude)
    {
        IsIncluded = include;
        IsExcluded = exclude;
        Changed?.Invoke();
    }
}
