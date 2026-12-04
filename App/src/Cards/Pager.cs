namespace Markwardt.SteamCurator;

/// <summary>Which page of a long list is shown, and the buttons that turn to another.</summary>
internal interface IPager : INotifyPropertyChanged
{
    /// <summary>Gets the number of things on a page.</summary>
    int PageSize { get; }

    /// <summary>Gets the shown page, counting from zero.</summary>
    int Page { get; }

    /// <summary>Gets the number of pages, at least one.</summary>
    int PageCount { get; }

    /// <summary>Gets the shown page and the number of pages, worded.</summary>
    string Text { get; }

    /// <summary>Gets whether there is more than one page.</summary>
    bool IsNeeded { get; }

    /// <summary>Gets or sets whether a further page is being read, so that none can be turned to yet.</summary>
    bool IsBusy { get; set; }

    /// <summary>Gets the command that turns to the first page.</summary>
    IRelayCommand FirstCommand { get; }

    /// <summary>Gets the command that turns to the page before.</summary>
    IRelayCommand PreviousCommand { get; }

    /// <summary>Gets the command that turns to the page after.</summary>
    IRelayCommand NextCommand { get; }

    /// <summary>Sets what is shown.</summary>
    /// <param name="page">The page, brought into range if there is no such page.</param>
    /// <param name="count">The number of things in all pages together.</param>
    void Show(int page, int count);
}

/// <inheritdoc cref="IPager" />
internal sealed partial class Pager : ObservableObject, IPager
{
    /// <summary>Initializes a new instance of the <see cref="Pager"/> class.</summary>
    /// <param name="turn">Carries out a turn to the given page, then calls <see cref="Show"/>.</param>
    /// <param name="pageSize">The number of things on a page.</param>
    public Pager(Action<int> turn, int pageSize = 24)
    {
        PageSize = pageSize;
        FirstCommand = new RelayCommand(() => turn(0), () => Page > 0);
        PreviousCommand = new RelayCommand(() => turn(Page - 1), () => Page > 0);
        NextCommand = new RelayCommand(() => turn(Page + 1), () => Page + 1 < PageCount && !IsBusy);
    }

    /// <inheritdoc />
    public int PageSize { get; }

    /// <inheritdoc />
    public int Page { get; private set; }

    /// <inheritdoc />
    public int PageCount { get; private set; } = 1;

    /// <inheritdoc />
    public string Text => string.Create(CultureInfo.InvariantCulture, $"Page {Page + 1:N0} of {PageCount:N0}");

    /// <inheritdoc />
    public bool IsNeeded => PageCount > 1;

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    /// <inheritdoc />
    public IRelayCommand FirstCommand { get; }

    /// <inheritdoc />
    public IRelayCommand PreviousCommand { get; }

    /// <inheritdoc />
    public IRelayCommand NextCommand { get; }

    /// <inheritdoc />
    public void Show(int page, int count)
    {
        PageCount = Math.Max(1, (count + PageSize - 1) / PageSize);
        Page = Math.Clamp(page, 0, PageCount - 1);
        OnPropertyChanged(string.Empty);
        Reconsider();
    }

    partial void OnIsBusyChanged(bool value)
        => Reconsider();

    private void Reconsider()
    {
        FirstCommand.NotifyCanExecuteChanged();
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
    }
}
