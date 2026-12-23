namespace Markwardt.SteamCurator.Tests;

/// <summary>The marks made on a <see cref="RatingPage"/>, and what an order of suggestions comes to by them.</summary>
internal sealed class RatingMarks
{
    private readonly Dictionary<(string Group, uint AppId), bool> marks = [];
    private readonly PairwiseAccuracy accuracy = new();

    /// <summary>Initializes a new instance of the <see cref="RatingMarks"/> class.</summary>
    /// <param name="text">The marks as the page saves them. A line that is not one is passed over.</param>
    public RatingMarks(string text)
    {
        foreach (string line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] parts = line.Split('|');
            if (parts.Length == 3 && uint.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out uint appId) && parts[2] is "y" or "n")
            {
                marks[(parts[0], appId)] = parts[2] == "y";
            }
        }
    }

    /// <summary>Gets how many games are marked.</summary>
    public int Count => marks.Count;

    /// <summary>Gets how much of the top of an order was wanted.</summary>
    /// <param name="group">The group.</param>
    /// <param name="order">Its games in order.</param>
    /// <param name="depth">How many of the first count.</param>
    /// <returns>The share of the marked ones marked yes, or NaN with none marked, and how many of them are not marked.</returns>
    public (double Share, int Unmarked) Top(string group, IReadOnlyList<uint> order, int depth)
    {
        List<uint> top = order.Take(depth).ToList();
        List<bool> found = top.Where(x => marks.ContainsKey((group, x))).Select(x => marks[(group, x)]).ToList();
        return (found.Count == 0 ? double.NaN : found.Count(x => x) / (double)found.Count, top.Count - found.Count);
    }

    /// <summary>Gets how often a game marked yes is above one marked no.</summary>
    /// <param name="group">The group.</param>
    /// <param name="order">Its games in order.</param>
    /// <returns>From 0 to 1, or NaN without both.</returns>
    public double Accuracy(string group, IReadOnlyList<uint> order)
    {
        List<(bool IsWanted, double Score)> found = order.Select((x, i) => (AppId: x, Place: i))
            .Where(x => marks.ContainsKey((group, x.AppId)))
            .Select(x => (marks[(group, x.AppId)], -(double)x.Place))
            .ToList();
        return accuracy.Measure(found.Where(x => x.IsWanted).Select(x => x.Score).ToList(), found.Where(x => !x.IsWanted).Select(x => x.Score).ToList());
    }
}
