namespace Markwardt.SteamCurator;

/// <summary>A tag or trait that the shown games can be required to have, or not to have.</summary>
internal interface ITagChoice : INotifyPropertyChanged
{
    /// <summary>Raised when the choice starts or stops being included or excluded.</summary>
    event Action? Changed;

    /// <summary>Gets the tag's id, or the trait's value.</summary>
    int Id { get; }

    /// <summary>Gets the name shown.</summary>
    string Name { get; }

    /// <summary>Gets whether games must have it.</summary>
    bool IsIncluded { get; }

    /// <summary>Gets whether games must not have it.</summary>
    bool IsExcluded { get; }

    /// <summary>Gets the command that toggles requiring it.</summary>
    IRelayCommand IncludeCommand { get; }

    /// <summary>Gets the command that toggles forbidding it.</summary>
    IRelayCommand ExcludeCommand { get; }

    /// <summary>Includes it, excludes it or neither, without raising <see cref="Changed"/>.</summary>
    /// <param name="isIncluded">Whether games must have it.</param>
    /// <param name="isExcluded">Whether games must not have it. Never together with <paramref name="isIncluded"/>.</param>
    void Set(bool isIncluded, bool isExcluded);

    /// <summary>Stops including or excluding it, without raising <see cref="Changed"/>.</summary>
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
    public void Set(bool isIncluded, bool isExcluded)
    {
        IsIncluded = isIncluded;
        IsExcluded = isExcluded;
    }

    /// <inheritdoc />
    public void Reset()
        => Set(false, false);

    private void Choose(bool include, bool exclude)
    {
        Set(include, exclude);
        Changed?.Invoke();
    }
}
