namespace Markwardt.SteamCurator;

/// <summary>The reviews at the foot of a game's information screen.</summary>
internal sealed partial class ReviewsView : UserControl
{
    private IGameReviews? reviews;

    /// <summary>Initializes a new instance of the <see cref="ReviewsView"/> class.</summary>
    public ReviewsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (reviews is not null)
            {
                reviews.Turned -= ShowStart;
            }

            reviews = DataContext as IGameReviews;
            if (reviews is not null)
            {
                reviews.Turned += ShowStart;
            }
        };
    }

    // A new page is read from its start, which the pager below it has usually scrolled past.
    private void ShowStart()
        => ReviewsHeading.BringIntoView();
}
