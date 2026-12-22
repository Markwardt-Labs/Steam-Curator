namespace Markwardt.SteamCurator.Tests;

public sealed class NotePreferenceTests
{
    private readonly NotePreference preference = new();
    private readonly DescriptorTree tree = new TestDescribing().Tree("Gore", "Traps");

    [Fact]
    public void ScoresWhatIsSaidOfAGameByItsAppraisal()
    {
        (bool IsLiked, Appraisal? Appraisal, int Score)[] expected =
        [
            (true, Appraisal.Like, 17),
            (true, Appraisal.Favorite, 33),
            (true, Appraisal.Hate, 8),
            (false, Appraisal.Hate, -33),
            (false, Appraisal.Favorite, -8),
            (false, null, -17)
        ];

        Assert.Equal(expected.Select(x => x.Score), expected.Select(x => Assert.Single(Score([Note(1, 1, x.IsLiked)], x.Appraisal)).Value));
    }

    [Fact]
    public void GamesAddUpToAHundredAtMost()
    {
        Assert.Equal(100, Score(Enumerable.Range(1, 3).Select(x => Note((uint)x, 1, true)), Appraisal.Favorite)[1]);
        Assert.Equal(-100, Score(Enumerable.Range(1, 9).Select(x => Note((uint)x, 1, false)), Appraisal.Hate)[1]);
    }

    [Fact]
    public void WhatCancelsOutAndWhatIsNoLongerThereIsLeftOut()
        => Assert.Empty(Score([Note(1, 1, true), Note(2, 1, false), Note(3, 9, true)], Appraisal.Like));

    private IReadOnlyDictionary<int, int> Score(IEnumerable<GameNote> notes, Appraisal? appraisal)
        => preference.Score(tree, notes, _ => appraisal);

    private GameNote Note(uint appId, int descriptorId, bool isLiked)
        => new() { AppId = appId, IsRead = true, Marks = [new() { DescriptorId = descriptorId, IsLiked = isLiked }] };
}
