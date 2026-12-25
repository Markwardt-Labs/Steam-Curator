namespace Markwardt.SteamCurator.Tests;

public sealed class SteamStoreTests
{
    private readonly string items = """
        {"response":{"store_items":[
          {"success":1,"appid":620,"name":"Portal 2","tags":[{"tagid":1664,"weight":9},{"tagid":3859,"weight":8}],
           "reviews":{"summary_filtered":{"review_count":393682,"percent_positive":98,"review_score_label":"Overwhelmingly Positive"}},
           "basic_info":{"short_description":"Portals &amp; cake","developers":[{"name":"Valve"}],"publishers":[{"name":"Valve"}]},
           "assets":{"asset_url_format":"steam/apps/620/${FILENAME}?t=1","header":"h/header.jpg","header_2x":"h/header_2x.jpg","library_hero":"l/library_hero.jpg","library_capsule":"p/library_600x900.jpg"},
           "release":{"steam_release_date":1303171200},
           "best_purchase_option":{"formatted_final_price":"$9.99"},
           "screenshots":{"all_ages_screenshots":[{"filename":"steam/apps/620/ss_a.jpg?t=1"}]},
           "full_description_bbcode":"[h2]Story[/h2][p]A [b]sequel[/b] [sic].[/p][img src=\"x\"][/img][img src=\"{STEAM_APP_IMAGE}/extras/a.avif\"][/img][list][*]One[*]Two[/list]"},
          {"success":15,"appid":999,"name":""}
        ]}}
        """;

    [Fact]
    public async Task ReadsTagsSortedByName()
    {
        SteamStore store = Create("""{"response":{"tags":[{"tagid":2,"name":"Puzzle"},{"tagid":1,"name":"Action"}]}}""", out _);

        IReadOnlyList<StoreTag> tags = await store.GetTags(TestContext.Current.CancellationToken);

        Assert.Equal(["Action", "Puzzle"], tags.Select(x => x.Name));
    }

    [Fact]
    public async Task ReadsGamesAndSkipsOnesTheStoreNoLongerShows()
    {
        SteamStore store = Create(items, out _);

        StoreGame game = Assert.Single(await store.GetGames([620, 999], "US", TestContext.Current.CancellationToken));

        Assert.Equal("Portal 2", game.Name);
        Assert.Equal([1664, 3859], game.TagIds);
        Assert.Equal("98% of 393,682", game.RatingText);
        Assert.Equal("Overwhelmingly Positive", game.ReviewLabel);
    }

    [Fact]
    public async Task ReadsWhatADetailedGameOffers()
    {
        SteamStore store = Create("""
            {"response":{"store_items":[{"success":1,"appid":620,"name":"Portal 2",
              "platforms":{"windows":true,"mac":false,"steamos_linux":true,"steam_deck_compat_category":3},
              "categories":{"supported_player_categoryids":[2,1,9,999],"feature_categoryids":[22,23,23,13,999],"controller_categoryids":[28]},
              "supported_languages":[
                {"elanguage":2,"supported":true,"full_audio":true,"subtitles":true},
                {"elanguage":0,"supported":true,"full_audio":true,"subtitles":true},
                {"elanguage":1,"supported":true,"full_audio":false,"subtitles":true},
                {"elanguage":10,"supported":false,"full_audio":true,"subtitles":true},
                {"elanguage":-1,"supported":true}]}]}}
            """, out FakeHttp http);

        StoreGameDetails details = (await store.GetDetails(620, "US", TestContext.Current.CancellationToken))!;

        Assert.Equal(["Windows", "Linux"], details.Platforms);
        Assert.Equal("Verified", details.DeckStatus);
        Assert.Equal(["Single-player", "Multi-player", "Co-op"], details.PlayerModes);
        Assert.Equal(["Steam Achievements", "Steam Cloud", "Captions", "Full controller support"], details.Features);
        Assert.Equal(["English", "French", "German"], details.InterfaceLanguages);
        Assert.Equal(["English", "French"], details.AudioLanguages);
        Assert.Equal(["English", "French", "German"], details.SubtitleLanguages);
        Assert.Contains("include_platforms", Uri.UnescapeDataString(http.Requests[0].Url));
        Assert.Contains("include_supported_languages", Uri.UnescapeDataString(http.Requests[0].Url));
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, "Unsupported")]
    [InlineData(2, "Playable")]
    public async Task NamesTheSteamDeckStatus(int category, string? expected)
    {
        SteamStore store = Create("""{"response":{"store_items":[{"success":1,"appid":620,"name":"Portal 2","platforms":{"steam_deck_compat_category":""" + category + "}}]}}", out _);

        StoreGameDetails details = (await store.GetDetails(620, "US", TestContext.Current.CancellationToken))!;

        Assert.Equal(expected, details.DeckStatus);
    }

    [Theory]
    [InlineData("""{"formatted_final_price":"$7.49","formatted_original_price":"$14.99","discount_pct":50,"active_discounts":[{"discount_end_date":1796666400}]}""", "$14.99", 50, 1796666400L)]
    [InlineData("""{"formatted_final_price":"$14.99","formatted_original_price":"$14.99","discount_pct":0}""", null, 0, null)]
    [InlineData("""{"formatted_final_price":"$7.49","formatted_original_price":"$14.99","discount_pct":50,"hide_discount_pct_for_compliance":true}""", null, 0, null)]
    [InlineData("""{"formatted_final_price":"$7.49","formatted_original_price":"$14.99","discount_pct":50}""", "$14.99", 50, null)]
    public async Task ReadsTheDiscountOfADetailedGame(string option, string? original, int percent, long? ends)
    {
        SteamStore store = Create("""{"response":{"store_items":[{"success":1,"appid":620,"name":"Portal 2","best_purchase_option":""" + option + "}]}}", out _);

        StoreGameDetails details = (await store.GetDetails(620, "US", TestContext.Current.CancellationToken))!;

        Assert.Equal(original, details.OriginalPrice);
        Assert.Equal(percent, details.DiscountPercent);
        Assert.Equal(ends is long end ? DateTimeOffset.FromUnixTimeSeconds(end) : null, details.DiscountEnds);
    }

    [Fact]
    public async Task AsksForNoMoreThanAHundredGamesAtATime()
    {
        SteamStore store = Create("""{"response":{}}""", out FakeHttp http);

        await store.GetGames(Enumerable.Range(1, 201).Select(x => (uint)x).ToList(), "US", TestContext.Current.CancellationToken);

        Assert.Equal(3, http.Requests.Count);
    }

    [Fact]
    public async Task ReadsDetails()
    {
        SteamStore store = Create(items, out _);

        StoreGameDetails details = (await store.GetDetails(620, "US", TestContext.Current.CancellationToken))!;

        Assert.Equal("Portals & cake", details.ShortDescription);
        Assert.Equal("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/620/l/library_hero.jpg?t=1", details.BannerUrl);
        Assert.Equal("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/620/logo.png?t=1", details.LogoUrl);
        Assert.Equal("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/620/h/header_2x.jpg?t=1", details.HeaderLargeUrl);
        Assert.Equal(["https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/620/ss_a.600x338.jpg?t=1"], details.ScreenshotUrls);
        Assert.Equal(["Valve"], details.Developers);
        Assert.Equal(2011, details.ReleaseDate!.Value.Year);
        Assert.Equal("$9.99", details.Price);
        Assert.Equal("Story\n\nA sequel [sic].\n\n• One\n• Two", details.Description);
        Assert.StartsWith("[h2]Story[/h2]", details.DescriptionMarkup);
        Assert.Contains("[img src=\"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/620/extras/a.avif\"]", details.DescriptionMarkup);
    }

    [Fact]
    public async Task AGameWithoutHeroArtIsShownByItsSmallBannerWithNoLogoOverIt()
    {
        SteamStore store = Create(
            """
            {"response":{"store_items":[{"success":1,"appid":1,"name":"Game",
              "assets":{"asset_url_format":"apps/${FILENAME}","header":"header.jpg"}}]}}
            """,
            out _);

        StoreGameDetails details = (await store.GetDetails(1, "US", TestContext.Current.CancellationToken))!;

        Assert.Equal(details.HeaderUrl, details.BannerUrl);
        Assert.Null(details.LogoUrl);
        Assert.Null(details.HeaderLargeUrl);
    }

    [Fact]
    public async Task ReadsMatureScreenshotsAmongTheOthersInTheStoresOrder()
    {
        SteamStore store = Create(
            """
            {"response":{"store_items":[{"success":1,"appid":1,"name":"Game",
              "assets":{"asset_url_format":"apps/${FILENAME}"},
              "screenshots":{
                "all_ages_screenshots":[{"filename":"b.jpg","ordinal":2},{"filename":"d.jpg","ordinal":4}],
                "mature_content_screenshots":[{"filename":"a.jpg","ordinal":1},{"filename":"c.jpg","ordinal":3}]}}]}}
            """,
            out _);

        StoreGameDetails details = (await store.GetDetails(1, "US", TestContext.Current.CancellationToken))!;

        Assert.Equal(["a", "b", "c", "d"], details.ScreenshotUrls.Select(x => x.Split('/')[^1].Split('.')[0]));
    }

    [Fact]
    public async Task ReadsEveryVideoAndThenEveryScreenshot()
    {
        string screenshots = string.Join(",", Enumerable.Range(1, 8).Select(x => $$"""{"filename":"s{{x}}.jpg?t=1","ordinal":{{x}}}"""));
        SteamStore store = Create(
            $$$"""
            {"response":{"store_items":[{"success":1,"appid":1,"name":"Game",
              "screenshots":{"all_ages_screenshots":[{{{screenshots}}}]},
              "trailers":{
                "highlights":[
                  {"trailer_name":"Launch","trailer_url_format":"t/1/${FILENAME}?t=2","screenshot_medium":"small.jpg","screenshot_full":"full.jpg",
                   "adaptive_trailers":[{"cdn_path":"1/dash_av1.mpd","encoding":"dash_av1"},{"cdn_path":"1/dash_h264.mpd","encoding":"dash_h264"},{"cdn_path":"1/hls.m3u8","encoding":"hls_h264"}]},
                  {"trailer_name":"Unplayable","trailer_url_format":"t/9/${FILENAME}","screenshot_medium":"small.jpg","adaptive_trailers":[{"cdn_path":"9/dash_av1.mpd","encoding":"dash_av1"}]}],
                "other_trailers":[
                  {"trailer_name":"Teaser","trailer_url_format":"t/2/${FILENAME}","screenshot_medium":"small.jpg",
                   "adaptive_trailers":[{"cdn_path":"2/dash_h264.mpd","encoding":"dash_h264"}]}]}}]}}
            """,
            out FakeHttp http);

        StoreGameDetails details = (await store.GetDetails(1, "US", TestContext.Current.CancellationToken))!;

        Assert.Contains("include_trailers", Uri.UnescapeDataString(Assert.Single(http.Requests).Url));
        Assert.Equal(10, details.Media.Count);
        string assets = "https://shared.akamai.steamstatic.com/store_item_assets/";
        string videos = "https://video.akamai.steamstatic.com/store_trailers/";
        Assert.Equal(
            new StoreMedia { Name = "Launch", ThumbnailUrl = assets + "t/1/small.jpg?t=2", ImageUrl = assets + "t/1/full.jpg?t=2", VideoUrl = videos + "1/hls.m3u8" },
            details.Media[0]);
        Assert.Equal(
            new StoreMedia { Name = "Teaser", ThumbnailUrl = assets + "t/2/small.jpg", ImageUrl = assets + "t/2/small.jpg", VideoUrl = videos + "2/dash_h264.mpd" },
            details.Media[1]);
        Assert.Equal(new StoreMedia { ThumbnailUrl = assets + "s1.116x65.jpg?t=1", ImageUrl = assets + "s1.jpg?t=1" }, details.Media[2]);
        Assert.Equal(assets + "s8.jpg?t=1", details.Media[^1].ImageUrl);
        Assert.Equal(6, details.ScreenshotUrls.Count);
    }

    [Theory]
    [InlineData("\"categories\":{\"supported_player_categoryids\":[2,1,9,38]}", GameTraits.SinglePlayer | GameTraits.Multiplayer | GameTraits.CoOp)]
    [InlineData("\"categories\":{\"supported_player_categoryids\":[2],\"feature_categoryids\":[1,9]}", GameTraits.SinglePlayer)]
    [InlineData("\"content_descriptorids\":[1,3,4,5]", GameTraits.Adult)]
    [InlineData("\"content_descriptorids\":[1,2,4,5]", GameTraits.None)]
    [InlineData("\"type\":0", GameTraits.None)]
    public async Task ReadsHowAGameIsPlayedAndWhomItIsFor(string properties, object expected)
    {
        SteamStore store = Create($$$"""{"response":{"store_items":[{"success":1,"appid":1,"name":"Game",{{{properties}}}}]}}""", out _);

        StoreGame game = Assert.Single(await store.GetGames([1], "US", TestContext.Current.CancellationToken));

        Assert.Equal((GameTraits)expected, game.Traits);
    }

    [Theory]
    [InlineData(GameTraits.None, "", "category3")]
    [InlineData(GameTraits.None, "", "descids")]
    [InlineData(GameTraits.SinglePlayer | GameTraits.CoOp, "&category3=2,9", "descids")]
    [InlineData(GameTraits.Adult, "&descids=3", "category3")]
    [InlineData(GameTraits.Multiplayer | GameTraits.Adult, "&category3=1&descids=3", "tags=")]
    public async Task SearchRequiresTraits(object traits, string expected, string absent)
    {
        SteamStore store = Create("""{"success":1,"total_count":0,"results_html":""}""", out FakeHttp http);

        await store.Search(new() { RequiredTraits = (GameTraits)traits, Count = 50, Country = "US" }, TestContext.Current.CancellationToken);

        string url = Assert.Single(http.Requests).Url;
        // Sent with every search, so that the store hides nothing.
        Assert.Contains("&ignore_preferences=1", url);
        Assert.Contains(expected, url);
        Assert.DoesNotContain(absent, url);
    }

    [Fact]
    public async Task SearchSendsTheFiltersAndReadsTheIds()
    {
        SteamStore store = Create("""{"success":1,"total_count":80,"results_html":"<a data-ds-appid=\"10\"></a><a data-ds-appid=\"20\"></a>"}""", out FakeHttp http);

        StoreSearchPage page = await store.Search(new() { Term = "half life", IncludedTags = [1, 2], ExcludedTags = [3], Start = 50, Count = 50, Country = "CA" }, TestContext.Current.CancellationToken);

        Assert.Equal([10u, 20u], page.AppIds);
        Assert.Equal(80, page.Total);
        string url = Assert.Single(http.Requests).Url;
        Assert.Contains("sort_by=Reviews_DESC", url);
        Assert.Contains("start=50&count=50&cc=CA&term=half%20life&tags=1,2&untags=3", url);
    }

    [Theory]
    [InlineData("""{"formatted_final_price":"$7.49","formatted_original_price":"$14.99","discount_pct":50}""", "$7.49", "$14.99", 50)]
    [InlineData("""{"formatted_final_price":"$14.99","formatted_original_price":"$14.99","discount_pct":0}""", "$14.99", null, 0)]
    [InlineData("""{"formatted_final_price":"$7.49","formatted_original_price":"$14.99","discount_pct":50,"price_cannot_be_displayed_as_discount":true}""", "$7.49", null, 0)]
    public async Task ReadsThePriceTheGamePlaysAtAndWhatItWasBeforeADiscount(string option, string price, string? original, int percent)
    {
        SteamStore store = Create($$$"""{"response":{"store_items":[{"success":1,"appid":1,"name":"Game","best_purchase_option":{{{option}}}}]}}""", out FakeHttp _);

        StoreGame game = Assert.Single(await store.GetGames([1], "US", TestContext.Current.CancellationToken));

        Assert.Equal(price, game.PriceText);
        Assert.Equal(original, game.OriginalPriceText);
        Assert.Equal(percent, game.DiscountPercent);
        Assert.Equal(percent > 0, game.IsDiscounted);
    }

    [Fact]
    public async Task AFreeGameIsPricedAsFree()
    {
        SteamStore store = Create("""{"response":{"store_items":[{"success":1,"appid":1,"name":"Game","is_free":true}]}}""", out FakeHttp _);

        StoreGame game = Assert.Single(await store.GetGames([1], "US", TestContext.Current.CancellationToken));

        Assert.Equal("Free", game.PriceText);
    }

    [Theory]
    [InlineData("\"best_purchase_option\":{\"final_price_in_cents\":\"599\"}", "5.99", false)]
    [InlineData("\"is_free\":true", "0", false)]
    [InlineData("\"best_purchase_option\":{}", null, false)]
    [InlineData("\"is_coming_soon\":true", null, true)]
    [InlineData("\"release\":{\"is_coming_soon\":true}", null, true)]
    public async Task ReadsThePriceAndWhetherTheGameIsStillToCome(string properties, string? price, bool isComingSoon)
    {
        SteamStore store = Create($$$"""{"response":{"store_items":[{"success":1,"appid":1,"name":"Game",{{{properties}}}}]}}""", out FakeHttp http);

        StoreGame game = Assert.Single(await store.GetGames([1], "US", TestContext.Current.CancellationToken));

        Assert.Equal(price is null ? null : decimal.Parse(price, CultureInfo.InvariantCulture), game.Price);
        Assert.Equal(isComingSoon, game.IsComingSoon);
        Assert.Contains("\"include_release\":true", Uri.UnescapeDataString(Assert.Single(http.Requests).Url));
    }

    [Fact]
    public async Task ReadsWhenAGameWasReleased()
    {
        SteamStore store = Create("""{"response":{"store_items":[{"success":1,"appid":1,"name":"Game","release":{"steam_release_date":1303171200}}]}}""", out _);

        StoreGame game = Assert.Single(await store.GetGames([1], "US", TestContext.Current.CancellationToken));

        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1303171200), game.ReleaseDate);
    }

    [Theory]
    [InlineData("Rating", "&sort_by=Reviews_DESC", "filter=")]
    [InlineData("Newest", "&sort_by=Released_DESC", "filter=")]
    [InlineData("Upcoming", "&filter=comingsoon&sort_by=Released_ASC", "Reviews")]
    [InlineData("Name", "&sort_by=Name_ASC", "filter=")]
    [InlineData("Price", "&sort_by=Price_ASC", "filter=")]
    public async Task SearchListsInTheOrderAskedFor(string order, string expected, string absent)
    {
        SteamStore store = Create("""{"success":1,"total_count":0,"results_html":""}""", out FakeHttp http);

        await store.Search(new() { Order = Enum.Parse<StoreSearchOrder>(order), Count = 50, Country = "US" }, TestContext.Current.CancellationToken);

        string url = Assert.Single(http.Requests).Url;
        Assert.Contains(expected, url);
        Assert.DoesNotContain(absent, url);
    }

    [Fact]
    public async Task SearchCanBeForUpcomingGamesInAnotherOrder()
    {
        SteamStore store = Create("""{"success":1,"total_count":0,"results_html":""}""", out FakeHttp http);

        await store.Search(new() { Order = StoreSearchOrder.Name, IsUpcomingOnly = true, Count = 50, Country = "US" }, TestContext.Current.CancellationToken);

        Assert.Contains("&filter=comingsoon&sort_by=Name_ASC&", Assert.Single(http.Requests).Url);
    }

    [Theory]
    [InlineData("US", 0, "&maxprice=free")]
    [InlineData("US", 10, "&maxprice=10")]
    [InlineData("US", 12, "&maxprice=15")]
    [InlineData("US", 60, "&maxprice=60")]
    [InlineData("US", 61, null)]
    [InlineData("CA", 10, null)]
    [InlineData("US", null, null)]
    public async Task SearchNarrowsByPriceOnlyWhereTheStoreMeansTheSameByIt(string country, int? highest, string? expected)
    {
        SteamStore store = Create("""{"success":1,"total_count":0,"results_html":""}""", out FakeHttp http);

        await store.Search(new() { MaximumPrice = highest, Count = 50, Country = country }, TestContext.Current.CancellationToken);

        string url = Assert.Single(http.Requests).Url;
        if (expected is null)
        {
            Assert.DoesNotContain("maxprice", url);
        }
        else
        {
            Assert.EndsWith(expected, url);
        }
    }

    [Fact]
    public async Task SearchWithNoMatchesIsEmpty()
    {
        SteamStore store = Create("""{"success":1,"total_count":0,"results_html":"none"}""", out _);

        Assert.Empty((await store.Search(new() { Term = "zzz", Count = 50, Country = "US" }, TestContext.Current.CancellationToken)).AppIds);
    }

    [Fact]
    public async Task UnreadableSearchResultsAreAnErrorRatherThanEmpty()
    {
        SteamStore store = Create("""{"success":1,"total_count":5,"results_html":"<a></a>"}""", out _);

        await Assert.ThrowsAsync<SteamStoreException>(() => store.Search(new() { Count = 50, Country = "US" }, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AsksForSimilarReleasedGamesWithTheTagFilters()
    {
        string similar = """
            {"response":{"store_items":[
              {"success":1,"appid":10,"name":"Close","type":0,"tags":[{"tagid":1}]},
              {"success":1,"appid":11,"name":"Close Demo","type":1}
            ]}}
            """;
        SteamStore store = Create(similar, out FakeHttp http);

        IReadOnlyList<StoreGame> games = await store.GetSimilar(620, [1, 2], [3], 200, "CA", TestContext.Current.CancellationToken);

        Assert.Equal(["Close"], games.Select(x => x.Name));
        string url = Uri.UnescapeDataString(Assert.Single(http.Requests).Url);
        Assert.Contains("IStoreQueryService/MoreLikeThis", url);
        Assert.Contains("\"item_id\":{\"appid\":620},\"count\":200", url);
        Assert.Contains("\"released_only\":true,\"tagids_must_match\":[{\"tagids\":[1]},{\"tagids\":[2]}],\"tagids_exclude\":[3]", url);
        Assert.Contains("\"include_release\":true", url);
    }

    [Fact]
    public async Task AGameWithNothingSimilarGivesNone()
    {
        SteamStore store = new(new HttpClient(new FakeHttp(_ => (HttpStatusCode.OK, "{\"response\":{}}")) { Result = "42" }));

        Assert.Empty(await store.GetSimilar(1, [], [], 10, "US", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AFailureReportedInTheHeaderIsNotTakenForNothing()
    {
        SteamStore store = new(new HttpClient(new FakeHttp(_ => (HttpStatusCode.OK, "{\"response\":{}}")) { Result = "15" }));

        await Assert.ThrowsAsync<SteamStoreException>(() => store.GetSimilar(1, [], [], 10, "US", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReadsWhatACardShows()
    {
        SteamStore store = Create(items, out _);

        StoreGameDetails card = Assert.Single(await store.GetCards([620], "US", TestContext.Current.CancellationToken));

        Assert.Equal("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/620/h/header.jpg?t=1", card.HeaderUrl);
        Assert.Equal("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/620/p/library_600x900.jpg?t=1", card.PosterUrl);
        Assert.Equal("Portals & cake", card.ShortDescription);
        Assert.StartsWith("Story", card.Description);
        Assert.Empty(card.DescriptionMarkup);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "{}", "limiting")]
    [InlineData(HttpStatusCode.InternalServerError, "{}", "500")]
    [InlineData(HttpStatusCode.OK, "<html>", "unexpected")]
    public async Task FailuresAreExplained(HttpStatusCode status, string body, string expected)
    {
        SteamStore store = new(new HttpClient(new FakeHttp(_ => (status, body))));

        SteamStoreException exception = await Assert.ThrowsAsync<SteamStoreException>(() => store.GetTags(TestContext.Current.CancellationToken));

        Assert.Contains(expected, exception.Message);
    }

    [Fact]
    public async Task ReadsReviews()
    {
        SteamStore store = Create("""
            {"response":{"query_summary":{"num_reviews":2,"review_score_desc":"Very Positive","total_positive":90,"total_negative":10},
             "cursor":"AoJ4+b/c=","total_matching":100,"reviews":[
              {"author":{"steamid":"76561198000000001","num_reviews":3,"playtime_forever":600,"playtime_at_review":120},"language":"french","review":"[b]Bien[/b]",
               "timestamp_created":1700000000,"timestamp_updated":1700100000,"voted_up":true,"votes_up":5,"votes_funny":4294967295,"comment_count":2,
               "steam_purchase":true,"received_for_free":true,"written_during_early_access":true,"refunded":true,"primarily_steam_deck":true,
               "developer_response":"Thanks","timestamp_dev_responded":1700200000},
              {"author":{"steamid":"2"},"review":"No","timestamp_created":1700000000,"voted_up":false}
            ]}}
            """, out _);

        StoreReviewPage page = await store.GetReviews(new() { AppId = 620, Kind = ReviewKind.Positive, Count = 10 }, TestContext.Current.CancellationToken);

        Assert.Equal("AoJ4+b/c=", page.Cursor);
        Assert.Equal(100, page.Total);
        StoreReview first = page.Reviews[0];
        Assert.Equal(
            new StoreReview
            {
                SteamId = "76561198000000001",
                Text = "[b]Bien[/b]",
                Language = "french",
                IsPositive = true,
                Created = DateTimeOffset.FromUnixTimeSeconds(1700000000),
                Updated = DateTimeOffset.FromUnixTimeSeconds(1700100000),
                HelpfulVotes = 5,
                FunnyVotes = 0,
                Comments = 2,
                ReviewerReviews = 3,
                PlayedMinutes = 600,
                PlayedMinutesAtReview = 120,
                IsSteamPurchase = true,
                IsReceivedForFree = true,
                IsEarlyAccess = true,
                IsRefunded = true,
                IsSteamDeck = true,
                Response = "Thanks",
                Responded = DateTimeOffset.FromUnixTimeSeconds(1700200000)
            },
            first);
        StoreReview second = page.Reviews[1];
        Assert.False(second.IsPositive);
        Assert.Equal(second.Created, second.Updated);
        Assert.Null(second.PlayedMinutesAtReview);
        Assert.Null(second.Response);
    }

    [Fact]
    public async Task AsksForTheMostHelpfulEnglishReviewsOfAllTime()
    {
        SteamStore store = Create("""{"response":{}}""", out FakeHttp http);

        StoreReviewPage page = await store.GetReviews(new() { AppId = 620, Kind = ReviewKind.Positive, Count = 10 }, TestContext.Current.CancellationToken);

        Assert.Empty(page.Reviews);
        Assert.StartsWith("https://api.steampowered.com/IUserReviewsService/GetAppReviews/v1/?input_json=", http.Requests[0].Url);
        Assert.Equal(
            """{"appid":620,"filter":0,"review_type":1,"purchase_type":0,"languages":["english"],"filter_offtopic_activity":true,"num_per_page":10,"cursor":"*","day_range":0}""",
            Uri.UnescapeDataString(http.Requests[0].Url.Split("input_json=")[1]));
    }

    [Fact]
    public async Task AsksForTheVerdictAndThePageChosen()
    {
        SteamStore store = Create("""{"response":{}}""", out FakeHttp http);

        await store.GetReviews(new() { AppId = 620, Kind = ReviewKind.Negative, Count = 10, Cursor = "a+b/c=" }, TestContext.Current.CancellationToken);

        Assert.DoesNotContain("+", http.Requests[0].Url);
        using JsonDocument input = JsonDocument.Parse(Uri.UnescapeDataString(http.Requests[0].Url.Split("input_json=")[1]));
        JsonElement root = input.RootElement;
        Assert.Equal(2, root.GetProperty("review_type").GetInt32());
        Assert.Equal("a+b/c=", root.GetProperty("cursor").GetString());
    }

    private SteamStore Create(string body, out FakeHttp http)
    {
        http = new(_ => (HttpStatusCode.OK, body));
        return new(new HttpClient(http));
    }
}
