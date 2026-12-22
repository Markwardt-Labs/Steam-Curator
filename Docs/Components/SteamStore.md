# Steam store data

SteamKit2 has no services for the store catalog, the wishlist or ignored games, so these go over HTTPS to the
store. Catalog and account requests are separate clients (`ISteamStore`, `ISteamAccount`) with separate HTTP
clients, so catalog requests can never carry the sign in.

## Catalog (no sign in)

- Tag names come from `IStoreService/GetTagList`.
- Names, tags, ratings, prices, release dates and details come from `IStoreBrowseService/GetItems`. It takes at most 100 games per
  request and silently drops the rest. Games the store no longer shows come back unsuccessful and unnamed.
- The price is `best_purchase_option.final_price_in_cents`, sent as a string, in hundredths of the country's
  currency even where it has no such unit. Free games have `is_free` instead. The price as worded is `formatted_final_price`. A discount, on lists as well as
  on detail, is `discount_pct` with `formatted_original_price`, and its end is in `active_discounts` on detail, unless
  `hide_discount_pct_for_compliance` or `price_cannot_be_displayed_as_discount` forbids showing it as one. Release data needs
  `include_release`. Games still to come mostly lack a price, and many a date.
- How a game is played comes with it, as player category ids (2 singleplayer, 1 multiplayer, 9 cooperative) and
  content descriptor ids (3 adult only sexual content), from `GetItems` and `MoreLikeThis` alike.
- The mature content note a developer writes comes with `include_ratings`, as `content_survey_notes` of
  `game_rating`, for many games at once, unlike the store's `appdetails`, which is rate limited.
- The upright cover art is the asset named `library_capsule`, the small banner with the title `header` (twice the
  size as `header_2x`) and the wide art without it `library_hero`. The logo made to lie over that art is not listed:
  it is `logo.png` at the root of the game's assets for most older games and few newer ones, which keep it under a
  folder that cannot be told, so the header is shown where it is missing.
- `GetItems` lists mature screenshots apart from all ages ones. Both are read, in their numbered order. A file
  name gives the full picture, and with a size before its extension (`.600x338`, `.116x65`) a smaller one.
- Trailers come from `GetItems` too, the highlights and then the others. Only adaptive streams are offered (HLS in
  H.264, DASH in H.264 and AV1), under `video.akamai.steamstatic.com/store_trailers/`; the app takes HLS, else
  H.264 DASH, and leaves out a trailer with neither. Their pictures are named through each trailer's own
  `trailer_url_format`, and not every trailer has a full sized one.
- Full descriptions come from `GetItems` as BBCode. The addresses of their pictures start with
  `{STEAM_APP_IMAGE}`, which stands for `steam/apps/<id>` under the asset root. Pictures are mostly AVIF with no
  other format offered, some WebP, and animations are MP4 and WebM videos with a poster picture.
- Similar games come from `IStoreQueryService/MoreLikeThis`. Its filter names must be exact, since unknown ones
  are silently ignored. Required tags apply to all of a game's tags, but excluded tags only to its foremost ones,
  and demos come back whatever type is asked for, so both are checked again on arrival. Only released games are
  asked for (`released_only`). It reports failure in the
  `X-eresult` header of an otherwise empty success, where 42 means nothing matched.
- Searching the whole store uses the store's search page results (`store.steampowered.com/search/results`), which takes
  tags to require and to exclude. The game ids are read out of the returned HTML.
  Player categories can only be required (`category3`, comma separated meaning all of them), and content
  descriptors likewise (`descids`). An anonymous search leaves out games with sexual content unless
  `ignore_preferences=1` is sent, so it always is.
  Matches with no readable id are treated as an error, so a changed page does not look like an empty search.
- The search is sorted by reviews (`Reviews_DESC`), newest released first (`Released_DESC`), by name (`Name_ASC`),
  or soonest first (`Released_ASC`) for games still to come, which `filter=comingsoon` limits it to. The review order
  is not an order of the percentage of positive reviews, so a rating limit cannot end a search early.
- `Reviews_DESC` with `filter=comingsoon` leaves out games without reviews, which is nearly all of them. `Name_ASC`
  starts with games that have an empty name, which are left out.
- It has no parameter for rating, release date or lowest price. `maxprice` is only honored for `free` and certain
  steps (5 to 35 by fives, then 40, 45, 50 and 60), which are US dollar amounts, so it is only sent for the US and
  the price is checked again on arrival. The Web API's `IStoreQueryService/Query` ignores these limits too.
- Steam answers HTTP 429 after a burst of searches, so a changed filter is searched only once it has rested.

- Details also ask for `include_platforms` and `include_supported_languages`. The Steam Deck status is
  `steam_deck_compat_category` (1 unsupported, 2 playable, 3 verified). Players and features are category ids, of which
  only the ones worth listing are named. Languages are numbered by Steam, not by the store's own names: the numbering
  was found by comparing many games' lists with their store pages, and a language without a known number is left out.

## Reviews (no sign in)

- They come from `IUserReviewsService/GetAppReviews`, which needs no key. The older `appreviews` address on the store
  only redirects.
- Only one verdict is asked for at a time (`review_type`), the most helpful first, English, Steam purchases and
  without off-topic activity. Left out, the most helpful are only taken from the last 30 days, so `day_range` is
  sent as 0 for all time.
- Pages are reached only in turn, each answer's `cursor` leading to the next. Past the last review the answer is
  empty and repeats the cursor.
- The number of matches is `total_matching`.
- Reviewers are named by Steam id alone. Their text is the same BBCode as descriptions.
- Anonymous answers may be cached for 10 minutes, and share a lower request limit.

## Account (signed in)

- The cookie is built from the Steam id and an access token that the SteamKit2 session issues from the
  refresh token. It is held in memory only.
- Both lists come from `dynamicstore/userdata`. A request that is not signed in still succeeds, with every list
  empty, so an answer with no owned packages is rejected rather than taken as an empty wishlist.
- Changes are the form posts the store's pages make (`api/addtowishlist`, `api/removefromwishlist`,
  `recommended/ignorerecommendation`). The store only requires that the `sessionid` field match the cookie.
- Redirects are not followed, since they lead to the sign in page.

## Connections

A connection that has sat unused for long, after the machine slept or a router forgot it, is often dead without
either end knowing, and the first request on it fails. So pooled connections are dropped after a minute idle and
five minutes of age, and a read whose connection fails is sent again, up to three times in all with a second and
then two seconds between. Only reads are, so nothing is ever done twice. The signed in client does the same.

## Stability

The tag list, `GetItems`, `MoreLikeThis` and `GetAppReviews` are Web API methods that need no key. Valve does not
document `MoreLikeThis`, the search page or any account request, and may change them without notice.
