namespace Markwardt.SteamCurator;

/// <summary>Reads the public catalog of the Steam store, which needs no sign in.</summary>
internal interface ISteamStore
{
    /// <summary>Reads the names of all store tags.</summary>
    /// <param name="cancellation">Abandons the request.</param>
    /// <returns>The tags, sorted by name.</returns>
    /// <exception cref="SteamStoreException">The store could not be read.</exception>
    Task<IReadOnlyList<StoreTag>> GetTags(CancellationToken cancellation = default);

    /// <summary>Reads the tags, ratings, prices and release dates of games.</summary>
    /// <param name="appIds">The games.</param>
    /// <param name="country">The two letter country code the store is viewed from.</param>
    /// <param name="cancellation">Abandons the request.</param>
    /// <returns>The games the store knows, which may be fewer than asked for.</returns>
    /// <exception cref="SteamStoreException">The store could not be read.</exception>
    Task<IReadOnlyList<StoreGame>> GetGames(IReadOnlyCollection<uint> appIds, string country, CancellationToken cancellation = default);

    /// <summary>Reads everything about one game.</summary>
    /// <param name="appId">The game.</param>
    /// <param name="country">The two letter country code, which decides the price.</param>
    /// <param name="cancellation">Abandons the request.</param>
    /// <returns>The details, or null if the store no longer shows the game.</returns>
    /// <exception cref="SteamStoreException">The store could not be read.</exception>
    Task<StoreGameDetails?> GetDetails(uint appId, string country, CancellationToken cancellation = default);

    /// <summary>Reads what a grid of games shows: names, ratings, tags, descriptions and pictures.</summary>
    /// <param name="appIds">The games.</param>
    /// <param name="country">The two letter country code the store is viewed from.</param>
    /// <param name="cancellation">Abandons the request.</param>
    /// <returns>The games the store knows, which may be fewer than asked for.</returns>
    /// <exception cref="SteamStoreException">The store could not be read.</exception>
    Task<IReadOnlyList<StoreGameDetails>> GetCards(IReadOnlyCollection<uint> appIds, string country, CancellationToken cancellation = default);

    /// <summary>Reads the games Steam considers similar to one, closest first.</summary>
    /// <param name="appId">The game to resemble.</param>
    /// <param name="includedTags">Tags the games must all have.</param>
    /// <param name="excludedTags">Tags the games should not have. The store only applies this to a game's foremost tags.</param>
    /// <param name="isUpcoming">Whether to read games yet to be released, rather than released ones.</param>
    /// <param name="count">The most games to return.</param>
    /// <param name="country">The two letter country code the store is viewed from.</param>
    /// <param name="cancellation">Abandons the request.</param>
    /// <returns>The games, which is empty if the store knows none.</returns>
    /// <exception cref="SteamStoreException">The store could not be read.</exception>
    Task<IReadOnlyList<StoreGame>> GetSimilar(uint appId, IReadOnlyCollection<int> includedTags, IReadOnlyCollection<int> excludedTags, bool isUpcoming, int count, string country, CancellationToken cancellation = default);

    /// <summary>Searches all games, whatever their content.</summary>
    /// <param name="query">What to search for.</param>
    /// <param name="cancellation">Abandons the request.</param>
    /// <returns>The page.</returns>
    /// <exception cref="SteamStoreException">The store could not be read.</exception>
    Task<StoreSearchPage> Search(StoreSearchQuery query, CancellationToken cancellation = default);

    /// <summary>Reads users' reviews of a game.</summary>
    /// <param name="query">Which reviews to read.</param>
    /// <param name="cancellation">Abandons the request.</param>
    /// <returns>The page, which is empty if no review matches or there are no more.</returns>
    /// <exception cref="SteamStoreException">The store could not be read.</exception>
    Task<StoreReviewPage> GetReviews(StoreReviewQuery query, CancellationToken cancellation = default);
}

/// <summary>Reads the catalog from Steam's web API and, for searches, the store's search page.</summary>
/// <param name="http">Sends the requests.</param>
internal sealed class SteamStore(HttpClient http) : ISteamStore
{
    // The most the store answers in one request; it silently drops the rest.
    private readonly int batchSize = 100;
    private readonly string assetRoot = "https://shared.akamai.steamstatic.com/store_item_assets/";
    private readonly string videoRoot = "https://video.akamai.steamstatic.com/store_trailers/";
    private readonly int adultDescriptor = 3;

    // The only highest prices the store search narrows by; it ignores any other.
    private readonly int[] searchPrices = [5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 60];
    private readonly (GameTraits Trait, int Category)[] playerCategories = [(GameTraits.SinglePlayer, 2), (GameTraits.Multiplayer, 1), (GameTraits.CoOp, 9)];
    private readonly Regex searchResult = new("data-ds-appid=\"(\\d+)\"", RegexOptions.Compiled);

    /// <inheritdoc />
    public async Task<IReadOnlyList<StoreTag>> GetTags(CancellationToken cancellation = default)
    {
        using JsonDocument document = await Fetch("https://api.steampowered.com/IStoreService/GetTagList/v1/?language=english", cancellation);
        return Items(Child(document.RootElement, "response"), "tags")
            .Select(tag => new StoreTag { Id = Number(tag, "tagid") ?? 0, Name = Text(tag, "name") ?? string.Empty })
            .Where(tag => tag.Id != 0 && tag.Name.Length > 0)
            .OrderBy(tag => tag.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StoreGame>> GetGames(IReadOnlyCollection<uint> appIds, string country, CancellationToken cancellation = default)
    {
        List<StoreGame> games = [];
        foreach (uint[] batch in appIds.Chunk(batchSize))
        {
            using JsonDocument document = await Browse(batch, country, new { include_tag_count = 20, include_reviews = true, include_release = true }, cancellation);
            games.AddRange(Found(document).Select(ReadGame));
        }

        return games;
    }

    /// <inheritdoc />
    public async Task<StoreGameDetails?> GetDetails(uint appId, string country, CancellationToken cancellation = default)
    {
        object request = new
        {
            include_tag_count = 20,
            include_reviews = true,
            include_basic_info = true,
            include_assets = true,
            include_release = true,
            include_full_description = true,
            include_screenshots = true,
            include_trailers = true
        };
        using JsonDocument document = await Browse([appId], country, request, cancellation);
        return Found(document).Select(item => ReadDetails(item) with { DescriptionMarkup = Markup(item, appId) }).FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StoreGameDetails>> GetCards(IReadOnlyCollection<uint> appIds, string country, CancellationToken cancellation = default)
    {
        object request = new
        {
            include_tag_count = 20,
            include_reviews = true,
            include_basic_info = true,
            include_assets = true,
            include_release = true,
            include_full_description = true,
            include_screenshots = true
        };
        List<StoreGameDetails> games = [];
        foreach (uint[] batch in appIds.Chunk(batchSize))
        {
            using JsonDocument document = await Browse(batch, country, request, cancellation);
            games.AddRange(Found(document).Select(ReadDetails));
        }

        return games;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StoreGame>> GetSimilar(uint appId, IReadOnlyCollection<int> includedTags, IReadOnlyCollection<int> excludedTags, bool isUpcoming, int count, string country, CancellationToken cancellation = default)
    {
        // The store silently ignores filters under any other names.
        string input = JsonSerializer.Serialize(new
        {
            query_name = "morelikethis",
            context = new { language = "english", country_code = country },
            item_id = new { appid = appId },
            count,
            filters = new
            {
                released_only = !isUpcoming,
                coming_soon_only = isUpcoming,
                tagids_must_match = includedTags.Select(tag => new { tagids = new[] { tag } }),
                tagids_exclude = excludedTags
            },
            data_request = new { include_tag_count = 20, include_reviews = true, include_release = true }
        });
        using JsonDocument document = await Fetch($"https://api.steampowered.com/IStoreQueryService/MoreLikeThis/v1/?input_json={Uri.EscapeDataString(input)}", cancellation);

        // Demos and the like come back among the games, whatever the type filter says.
        return Found(document)
            .Where(item => Number(item, "type") is null or 0)
            .Select(ReadGame)
            .ToList();
    }

    /// <inheritdoc />
    public async Task<StoreSearchPage> Search(StoreSearchQuery query, CancellationToken cancellation = default)
    {
        string order = query.Order switch
        {
            StoreSearchOrder.Newest => "sort_by=Released_DESC",
            StoreSearchOrder.Upcoming => "sort_by=Released_ASC",
            StoreSearchOrder.Name => "sort_by=Name_ASC",
            _ => "sort_by=Reviews_DESC"
        };
        if (query.IsUpcomingOnly || query.Order == StoreSearchOrder.Upcoming)
        {
            order = $"filter=comingsoon&{order}";
        }

        // category1=998 limits the results to games. Without ignore_preferences, an anonymous search hides sexual content.
        StringBuilder url = new($"https://store.steampowered.com/search/results/?infinite=1&category1=998&{order}&l=english&ignore_preferences=1");
        url.Append(CultureInfo.InvariantCulture, $"&start={query.Start}&count={query.Count}&cc={Uri.EscapeDataString(query.Country)}&term={Uri.EscapeDataString(query.Term)}");
        if (query.IncludedTags.Count > 0)
        {
            url.Append("&tags=").AppendJoin(',', query.IncludedTags);
        }

        if (query.ExcludedTags.Count > 0)
        {
            url.Append("&untags=").AppendJoin(',', query.ExcludedTags);
        }

        List<int> categories = playerCategories.Where(x => query.RequiredTraits.HasFlag(x.Trait)).Select(x => x.Category).ToList();
        if (categories.Count > 0)
        {
            url.Append("&category3=").AppendJoin(',', categories);
        }

        if (query.RequiredTraits.HasFlag(GameTraits.Adult))
        {
            url.Append(CultureInfo.InvariantCulture, $"&descids={adultDescriptor}");
        }

        if (SearchPrice(query) is string price)
        {
            url.Append("&maxprice=").Append(price);
        }

        using JsonDocument document = await Fetch(url.ToString(), cancellation);
        int? total = Number(document.RootElement, "total_count");
        List<uint> appIds = searchResult.Matches(Text(document.RootElement, "results_html") ?? string.Empty)
            .Select(match => uint.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .Distinct()
            .ToList();

        // Matches without any readable result mean the page changed shape, which must not look like an empty search.
        return total is null || (appIds.Count == 0 && total > query.Start)
            ? throw new SteamStoreException("The Steam store search sent an unexpected response.")
            : new() { AppIds = appIds, Total = total.Value };
    }

    /// <inheritdoc />
    public async Task<StoreReviewPage> GetReviews(StoreReviewQuery query, CancellationToken cancellation = default)
    {
        Dictionary<string, object> input = new()
        {
            ["appid"] = query.AppId,
            ["filter"] = (int)query.Sort,
            ["review_type"] = (int)query.Kind,
            ["purchase_type"] = query.Purchase switch { ReviewPurchase.All => 1, ReviewPurchase.Other => 2, _ => 0 },
            ["languages"] = new[] { query.IsAllLanguages ? "all" : "english" },
            ["filter_offtopic_activity"] = !query.IncludesOffTopic,
            ["num_per_page"] = query.Count,
            ["cursor"] = query.Cursor ?? "*"
        };

        // Left out, the most helpful are only taken from the last thirty days.
        if (query.Sort == ReviewSort.Helpful)
        {
            input["day_range"] = 0;
        }

        // The store ignores either end of a period without the other.
        if (query.Since is DateTimeOffset since)
        {
            input["date_range_start"] = since.ToUnixTimeSeconds();
            input["date_range_end"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        if (query.MinimumHours is int fewest)
        {
            input["playtime_min_hours"] = fewest;
        }

        if (query.MaximumHours is int most)
        {
            input["playtime_max_hours"] = most;
        }

        if (query.IsSteamDeckOnly)
        {
            input["primarily_steam_deck"] = true;
        }

        using JsonDocument document = await Fetch($"https://api.steampowered.com/IUserReviewsService/GetAppReviews/v1/?input_json={Uri.EscapeDataString(JsonSerializer.Serialize(input))}", cancellation);
        JsonElement response = Child(document.RootElement, "response");
        JsonElement summary = Child(response, "query_summary");
        return new()
        {
            Reviews = Items(response, "reviews").Select(ReadReview).ToList(),
            Cursor = Text(response, "cursor"),
            Total = Number(response, "total_matching") ?? 0,
            ScoreLabel = Text(summary, "review_score_desc"),
            Positive = Number(summary, "total_positive") ?? 0,
            Negative = Number(summary, "total_negative") ?? 0
        };
    }

    private StoreReview ReadReview(JsonElement item)
    {
        JsonElement author = Child(item, "author");
        DateTimeOffset created = Time(item, "timestamp_created") ?? DateTimeOffset.UnixEpoch;
        string? response = Text(item, "developer_response");
        return new()
        {
            SteamId = Text(author, "steamid") ?? string.Empty,
            Text = Text(item, "review") ?? string.Empty,
            Language = Text(item, "language") ?? string.Empty,
            IsPositive = Flag(item, "voted_up"),
            Created = created,
            Updated = Time(item, "timestamp_updated") ?? created,
            HelpfulVotes = Number(item, "votes_up") ?? 0,
            FunnyVotes = Number(item, "votes_funny") ?? 0,
            Comments = Number(item, "comment_count") ?? 0,
            ReviewerReviews = Number(author, "num_reviews") ?? 0,
            PlayedMinutes = Number(author, "playtime_forever") ?? 0,
            PlayedMinutesAtReview = Number(author, "playtime_at_review"),
            IsSteamPurchase = Flag(item, "steam_purchase"),
            IsReceivedForFree = Flag(item, "received_for_free"),
            IsEarlyAccess = Flag(item, "written_during_early_access"),
            IsRefunded = Flag(item, "refunded"),
            IsSteamDeck = Flag(item, "primarily_steam_deck"),
            Response = string.IsNullOrWhiteSpace(response) ? null : response,
            Responded = Time(item, "timestamp_dev_responded")
        };
    }

    private DateTimeOffset? Time(JsonElement parent, string property)
        => Number(parent, property) is int seconds && seconds > 0 ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null;

    // The store's price steps are in US dollars, so elsewhere they would not mean the amount asked for.
    private string? SearchPrice(StoreSearchQuery query)
    {
        if (query.Country != "US" || query.MaximumPrice is not decimal highest)
        {
            return null;
        }

        if (highest == 0)
        {
            return "free";
        }

        return searchPrices.Where(x => x >= highest).Select(x => x.ToString(CultureInfo.InvariantCulture)).FirstOrDefault();
    }

    // The addresses of pictures in a description start with a placeholder for the game's folder.
    private string Markup(JsonElement item, uint appId)
        => (Text(item, "full_description_bbcode") ?? string.Empty)
            .Replace("{STEAM_APP_IMAGE}", string.Create(CultureInfo.InvariantCulture, $"{assetRoot}steam/apps/{appId}"));

    private string ToPlainText(string markup)
    {
        string text = Regex.Replace(markup, @"\[img[^\]]*\].*?\[/img\]|\[video[^\]]*\].*?\[/video\]", string.Empty, RegexOptions.Singleline | RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\[\*\]", "\n• ");
        text = Regex.Replace(text, @"\[/?(p|h[1-6]|list|olist|table|tr|quote|code|hr)[^\]]*\]|\[br\]", "\n", RegexOptions.IgnoreCase);

        // Only known tags are removed, so that bracketed words in the description survive.
        text = Regex.Replace(text, @"\[/?(\*|b|i|u|s|strike|url|img|video|td|th|spoiler|noparse|color|size|center|expand|previewyoutube|dynamiclink)(=[^\]]*|\s[^\]]*)?\]", string.Empty, RegexOptions.IgnoreCase);
        text = WebUtility.HtmlDecode(text);
        text = Regex.Replace(text, @"[ \t\r]*\n[ \t\r]*", "\n");
        return Regex.Replace(text, @"\n{3,}", "\n\n").Trim();
    }

    private Task<JsonDocument> Browse(IEnumerable<uint> appIds, string country, object dataRequest, CancellationToken cancellation = default)
    {
        string input = JsonSerializer.Serialize(new
        {
            ids = appIds.Select(appId => new { appid = appId }),
            context = new { language = "english", country_code = country },
            data_request = dataRequest
        });
        return Fetch($"https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json={Uri.EscapeDataString(input)}", cancellation);
    }

    private async Task<JsonDocument> Fetch(string url, CancellationToken cancellation = default)
    {
        try
        {
            using HttpResponseMessage response = await http.GetAsync(url, cancellation);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                throw new SteamStoreException("Steam is limiting requests. Wait a minute and try again.");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new SteamStoreException($"The Steam store returned an error: {(int)response.StatusCode}.");
            }

            // The web API reports failures in a header beside an empty success: 1 is success, 42 is nothing matched.
            if (response.Headers.TryGetValues("X-eresult", out IEnumerable<string>? results) && results.FirstOrDefault() is string result and not ("1" or "42"))
            {
                throw new SteamStoreException($"The Steam store returned an error: result {result}.");
            }

            return JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellation));
        }
        catch (HttpRequestException exception)
        {
            throw new SteamStoreException("Could not reach the Steam store. Check your network and try again.", exception);
        }
        catch (OperationCanceledException exception) when (!cancellation.IsCancellationRequested)
        {
            throw new SteamStoreException("The Steam store did not respond in time. Try again.", exception);
        }
        catch (JsonException exception)
        {
            throw new SteamStoreException("The Steam store sent an unexpected response.", exception);
        }
    }

    // Items the store no longer shows come back unsuccessful and without a name.
    private IEnumerable<JsonElement> Found(JsonDocument document)
        => Items(Child(document.RootElement, "response"), "store_items")
            .Where(item => Number(item, "success") == 1 && Number(item, "appid") is not null && !string.IsNullOrEmpty(Text(item, "name")));

    private StoreGame ReadGame(JsonElement item)
    {
        JsonElement reviews = Child(Child(item, "reviews"), "summary_filtered");
        JsonElement release = Child(item, "release");
        int count = Number(reviews, "review_count") ?? 0;
        return new()
        {
            AppId = (uint)Number(item, "appid")!.Value,
            Name = Text(item, "name")!,
            TagIds = Items(item, "tags").Select(tag => Number(tag, "tagid")).OfType<int>().ToList(),
            Traits = ReadTraits(item),
            ReviewPercent = count > 0 ? Number(reviews, "percent_positive") : null,
            ReviewCount = count,
            ReviewLabel = Text(reviews, "review_score_label"),
            Price = ReadPrice(item),
            ReleaseDate = ReadReleaseDate(release),
            IsComingSoon = Flag(item, "is_coming_soon") || Flag(release, "is_coming_soon")
        };
    }

    // The amount is in hundredths of the currency whatever the currency, and is sent as text.
    private decimal? ReadPrice(JsonElement item)
    {
        if (Flag(item, "is_free"))
        {
            return 0;
        }

        string? cents = Text(Child(item, "best_purchase_option"), "final_price_in_cents");
        return long.TryParse(cents, NumberStyles.None, CultureInfo.InvariantCulture, out long amount) ? amount / 100m : null;
    }

    private DateTimeOffset? ReadReleaseDate(JsonElement release)
        => Number(release, "steam_release_date") is int released && released > 0 ? DateTimeOffset.FromUnixTimeSeconds(released) : null;

    private GameTraits ReadTraits(JsonElement item)
    {
        JsonElement categories = Child(item, "categories");
        GameTraits content = Contains(item, "content_descriptorids", adultDescriptor) ? GameTraits.Adult : GameTraits.None;
        return playerCategories
            .Where(x => Contains(categories, "supported_player_categoryids", x.Category))
            .Aggregate(content, (traits, x) => traits | x.Trait);
    }

    private bool Contains(JsonElement parent, string property, int value)
        => Items(parent, property).Any(x => x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out int number) && number == value);

    private StoreGameDetails ReadDetails(JsonElement item)
    {
        JsonElement info = Child(item, "basic_info");
        JsonElement assets = Child(item, "assets");
        string? format = Text(assets, "asset_url_format");
        string? banner = Text(assets, "library_hero") ?? Text(assets, "header");
        return new()
        {
            Game = ReadGame(item),
            ShortDescription = WebUtility.HtmlDecode(Text(info, "short_description") ?? string.Empty),
            Description = ToPlainText(Text(item, "full_description_bbcode") ?? string.Empty),
            BannerUrl = format is null || banner is null ? null : assetRoot + format.Replace("${FILENAME}", banner),
            HeaderUrl = format is null || Text(assets, "header") is not string header ? null : assetRoot + format.Replace("${FILENAME}", header),
            PosterUrl = format is null || Text(assets, "library_capsule") is not string poster ? null : assetRoot + format.Replace("${FILENAME}", poster),
            ScreenshotUrls = Screenshots(item)
                .Select(screenshot => Text(screenshot, "filename"))
                .OfType<string>()
                .Take(6)
                .Select(file => assetRoot + file.Replace(".jpg", ".600x338.jpg"))
                .ToList(),
            Media = ReadVideos(item).Concat(ReadPictures(item)).ToList(),
            Developers = Names(info, "developers"),
            Publishers = Names(info, "publishers"),
            ReleaseDate = ReadReleaseDate(Child(item, "release")),
            Price = Flag(item, "is_free") ? "Free" : Text(Child(item, "best_purchase_option"), "formatted_final_price")
        };
    }

    private IEnumerable<StoreMedia> ReadPictures(JsonElement item)
        => Screenshots(item)
            .Select(screenshot => Text(screenshot, "filename"))
            .OfType<string>()
            .Select(file => new StoreMedia { ThumbnailUrl = assetRoot + file.Replace(".jpg", ".116x65.jpg"), ImageUrl = assetRoot + file });

    // The foremost trailers come first, as on the store page.
    private IEnumerable<StoreMedia> ReadVideos(JsonElement item)
    {
        JsonElement trailers = Child(item, "trailers");
        foreach (JsonElement trailer in Items(trailers, "highlights").Concat(Items(trailers, "other_trailers")))
        {
            string? format = Text(trailer, "trailer_url_format");
            string? thumbnail = Text(trailer, "screenshot_medium");

            // Steam only streams whole trailers. HLS is asked for first, being the more widely playable.
            string? stream = Items(trailer, "adaptive_trailers")
                .Where(x => Text(x, "encoding") is "hls_h264" or "dash_h264")
                .OrderByDescending(x => Text(x, "encoding") == "hls_h264")
                .Select(x => Text(x, "cdn_path"))
                .FirstOrDefault();
            if (format is null || thumbnail is null || stream is null)
            {
                continue;
            }

            string Asset(string file)
                => assetRoot + format.Replace("${FILENAME}", file);

            yield return new()
            {
                ThumbnailUrl = Asset(thumbnail),
                ImageUrl = Asset(Text(trailer, "screenshot_full") ?? thumbnail),
                VideoUrl = videoRoot + stream,
                Name = Text(trailer, "trailer_name")
            };
        }
    }

    // The store lists mature screenshots apart from the others, each numbered by its place among them all.
    private IEnumerable<JsonElement> Screenshots(JsonElement item)
    {
        JsonElement screenshots = Child(item, "screenshots");
        return Items(screenshots, "all_ages_screenshots")
            .Concat(Items(screenshots, "mature_content_screenshots"))
            .OrderBy(screenshot => Number(screenshot, "ordinal"));
    }

    private IReadOnlyList<string> Names(JsonElement parent, string property)
        => Items(parent, property).Select(entry => Text(entry, "name")).OfType<string>().ToList();

    private JsonElement Child(JsonElement parent, string property)
        => parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(property, out JsonElement child) ? child : default;

    private IEnumerable<JsonElement> Items(JsonElement parent, string property)
    {
        JsonElement child = Child(parent, property);
        return child.ValueKind == JsonValueKind.Array ? child.EnumerateArray() : [];
    }

    private string? Text(JsonElement parent, string property)
    {
        JsonElement child = Child(parent, property);
        return child.ValueKind == JsonValueKind.String ? child.GetString() : null;
    }

    private int? Number(JsonElement parent, string property)
    {
        JsonElement child = Child(parent, property);
        return child.ValueKind == JsonValueKind.Number && child.TryGetInt32(out int value) ? value : null;
    }

    private bool Flag(JsonElement parent, string property)
        => Child(parent, property).ValueKind == JsonValueKind.True;
}
