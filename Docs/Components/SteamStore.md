# Steam store data

SteamKit2 has no services for the store catalog, the wishlist or ignored games, so these go over HTTPS to the
store. Catalog and account requests are separate clients (`ISteamStore`, `ISteamAccount`) with separate HTTP
clients, so catalog requests can never carry the sign in.

## Catalog (no sign in)

- Tag names come from `IStoreService/GetTagList`.
- Names, tags, ratings and details come from `IStoreBrowseService/GetItems`. It takes at most 100 games per
  request and silently drops the rest. Games the store no longer shows come back unsuccessful and unnamed.
- Searching all games uses the store's search page results (`store.steampowered.com/search/results`), sorted
  by reviews, which takes tags to require and to exclude. The game ids are read out of the returned HTML.
  Matches with no readable id are treated as an error, so a changed page does not look like an empty search.
- Steam answers HTTP 429 after a burst of searches, so a changed filter is searched only once it has rested.

## Account (signed in)

- The cookie is built from the Steam id and an access token that the SteamKit2 session issues from the
  refresh token. It is held in memory only.
- Both lists come from `dynamicstore/userdata`. A request that is not signed in still succeeds, with every list
  empty, so an answer with no owned packages is rejected rather than taken as an empty wishlist.
- Changes are the form posts the store's pages make (`api/addtowishlist`, `api/removefromwishlist`,
  `recommended/ignorerecommendation`). The store only requires that the `sessionid` field match the cookie.
- Redirects are not followed, since they lead to the sign in page.

## Stability

Only the tag list and `GetItems` belong to the Web API. The search page and every account request are
undocumented and Valve may change them without notice.
