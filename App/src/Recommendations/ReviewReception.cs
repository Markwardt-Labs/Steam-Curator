namespace Markwardt.SteamCurator;

/// <summary>How much what players made of a game raises or lowers its score as a suggestion.</summary>
internal interface IReviewReception
{
    /// <summary>Gets what a game's score is multiplied by.</summary>
    /// <param name="game">The game.</param>
    /// <returns>The factor, which is 1 for a game without reviews.</returns>
    double Factor(StoreGame game);
}

/// <inheritdoc />
internal sealed class ReviewReception : IReviewReception
{
    // Games with a worse reception than this percentage of positive reviews lose score, the more the further below it.
    private readonly double unharmedPercent = 70;

    // Below this rating the loss also grows exponentially, losing about two thirds more with every ten points. It goes by the
    // rating itself, not the estimate below. A single review counts for none of it, and each one after for an equal share more, up
    // to all of it at as many as Steam asks for before it names a rating, so that no single review makes a cliff.
    private readonly double poorPercent = 40;
    private readonly double poorScale = 10;
    private readonly int ratedReviews = 10;

    // How much a perfect reception raises a score, as a share of it. Games between the percentage above and a perfect one are raised in proportion.
    private readonly double receptionBonusShare = 0.6;

    // A game's percentage is first drawn toward a neutral one, as if it had this many more reviews at this percentage, so that a few
    // reviews say little and none say nothing.
    private readonly double neutralPercent = 75;
    private readonly double neutralReviews = 20;

    /// <inheritdoc />
    public double Factor(StoreGame game)
    {
        if (game.ReviewPercent is not int percent)
        {
            return 1;
        }

        double estimate = ((percent * game.ReviewCount) + (neutralPercent * neutralReviews)) / (game.ReviewCount + neutralReviews);
        // Squared below the line, so that a poorly received game falls away faster than its percentage does.
        double factor = estimate >= unharmedPercent
            ? 1 + (receptionBonusShare * (estimate - unharmedPercent) / (100 - unharmedPercent))
            : Math.Pow(estimate / unharmedPercent, 2);
        double proof = Math.Clamp((game.ReviewCount - 1.0) / (ratedReviews - 1), 0, 1);
        return percent < poorPercent ? factor * Math.Exp(proof * (percent - poorPercent) / poorScale) : factor;
    }
}
