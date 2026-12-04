namespace Markwardt.SteamCurator;

/// <summary>
/// How many cards of a grid are loaded: a few rows to begin with, and more as the end of them is scrolled to. The grid's
/// view says how many cards fit side by side and when that end is in sight, and the grid's owner decides what follows.
/// </summary>
internal interface ICardRows
{
    /// <summary>Raised when another number of cards fits side by side, which changes <see cref="Count"/>.</summary>
    event Action? Refitted;

    /// <summary>Raised, possibly again and again, while the second to last row is in sight or above it.</summary>
    event Action? EndReached;

    /// <summary>Gets the number of cards that fill the rows loaded.</summary>
    int Count { get; }

    /// <summary>Says how many cards fit side by side.</summary>
    /// <param name="columns">The number of columns.</param>
    void Fit(int columns);

    /// <summary>Says that the end of the loaded rows is in sight.</summary>
    void ReachEnd();

    /// <summary>Loads further rows.</summary>
    void Extend();

    /// <summary>Goes back to the first rows, for another list.</summary>
    void Restart();
}

/// <inheritdoc />
internal sealed class CardRows : ICardRows
{
    private readonly int firstRows = 4;
    private readonly int furtherRows = 2;
    private int rows;
    private bool isExtended;

    // As on a wide window, until the view says otherwise.
    private int columns = 6;

    /// <summary>Initializes a new instance of the <see cref="CardRows"/> class.</summary>
    public CardRows()
        => rows = firstRows;

    /// <inheritdoc />
    public event Action? Refitted;

    /// <inheritdoc />
    public event Action? EndReached;

    /// <inheritdoc />
    public int Count => rows * columns;

    /// <inheritdoc />
    public void Fit(int columns)
    {
        if (columns < 1 || columns == this.columns)
        {
            return;
        }

        // Once further rows have been loaded, no card of them is taken away by another width.
        rows = isExtended ? Math.Max(firstRows, (Count + columns - 1) / columns) : firstRows;
        this.columns = columns;
        Refitted?.Invoke();
    }

    /// <inheritdoc />
    public void ReachEnd()
        => EndReached?.Invoke();

    /// <inheritdoc />
    public void Extend()
    {
        isExtended = true;
        rows += furtherRows;
    }

    /// <inheritdoc />
    public void Restart()
    {
        isExtended = false;
        rows = firstRows;
    }
}
