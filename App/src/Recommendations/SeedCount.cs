namespace Markwardt.SteamCurator;

/// <summary>How many games of one appraisal are drawn from at random.</summary>
internal interface ISeedCount : INotifyPropertyChanged
{
    /// <summary>Gets the appraisal the games are drawn from.</summary>
    Appraisal Appraisal { get; }

    /// <summary>Gets the name of the appraisal.</summary>
    string Label { get; }

    /// <summary>Gets how many games are drawn.</summary>
    int Count { get; }

    /// <summary>Gets the command that draws one more.</summary>
    IRelayCommand IncreaseCommand { get; }

    /// <summary>Gets the command that draws one less.</summary>
    IRelayCommand DecreaseCommand { get; }

    /// <summary>Sets how many games are drawn, as the user does not.</summary>
    /// <param name="count">The number, held between none and the most.</param>
    void Set(int count);
}

/// <inheritdoc cref="ISeedCount" />
internal sealed partial class SeedCount : ObservableObject, ISeedCount
{
    private readonly int maximum;
    private readonly Action changed;

    /// <summary>Initializes a new instance of the <see cref="SeedCount"/> class.</summary>
    /// <param name="appraisal">The appraisal the games are drawn from.</param>
    /// <param name="count">How many are drawn at first.</param>
    /// <param name="maximum">The most that can be drawn.</param>
    /// <param name="changed">Called when the user changes the number.</param>
    public SeedCount(Appraisal appraisal, int count, int maximum, Action changed)
    {
        Appraisal = appraisal;
        Count = count;
        this.maximum = maximum;
        this.changed = changed;
        IncreaseCommand = new RelayCommand(() => Change(1), () => Count < this.maximum);
        DecreaseCommand = new RelayCommand(() => Change(-1), () => Count > 0);
    }

    /// <inheritdoc />
    public Appraisal Appraisal { get; }

    /// <inheritdoc />
    public string Label => Appraisal.ToString();

    /// <inheritdoc />
    [ObservableProperty]
    public partial int Count { get; private set; }

    /// <inheritdoc />
    public IRelayCommand IncreaseCommand { get; }

    /// <inheritdoc />
    public IRelayCommand DecreaseCommand { get; }

    /// <inheritdoc />
    public void Set(int count)
        => Count = Math.Clamp(count, 0, maximum);

    partial void OnCountChanged(int value)
    {
        IncreaseCommand?.NotifyCanExecuteChanged();
        DecreaseCommand?.NotifyCanExecuteChanged();
    }

    private void Change(int step)
    {
        Set(Count + step);
        changed();
    }
}
