namespace Markwardt.SteamCurator.Tests;

/// <summary>
/// A page on which suggestions are marked yes or no in a browser. The marks are kept by the browser, and saved as a file or
/// copied as text, a line for each of the group, the app id and y or n, with bars between.
/// </summary>
internal sealed class RatingPage
{
    private readonly int tagsShown = 8;

    /// <summary>Writes the page.</summary>
    /// <param name="groups">The suggestions of each group.</param>
    /// <param name="tagNames">The names of the store tags.</param>
    /// <returns>The page.</returns>
    public string Write(IReadOnlyList<RatingGroup> groups, IReadOnlyDictionary<int, string> tagNames)
    {
        StringBuilder page = new("""
            <!doctype html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <title>Rate Suggestions</title>
            <style>
            body { font-family: sans-serif; background: #1b2028; color: #dfe3e8; margin: 0 24px 90px; }
            a { color: #8ac7ff; text-decoration: none; }
            .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 14px; }
            .card { background: #262d38; border: 3px solid #262d38; border-radius: 8px; padding: 10px; display: flex; flex-direction: column; }
            .card img { width: 100%; aspect-ratio: 460 / 215; object-fit: cover; border-radius: 4px; }
            .card p { margin: 6px 0; font-size: 13px; }
            .tags { color: #97a3b3; flex: 1; }
            .card.y { border-color: #3fae5a; }
            .card.n { border-color: #b8474f; }
            button { font-size: 15px; padding: 7px 18px; margin-right: 8px; border: 0; border-radius: 5px; background: #3a4453; color: #fff; cursor: pointer; }
            .card.y button[data-v=y] { background: #3fae5a; }
            .card.n button[data-v=n] { background: #b8474f; }
            footer { position: fixed; left: 0; right: 0; bottom: 0; background: #11151b; padding: 12px 24px; }
            textarea { display: none; width: 100%; height: 120px; margin-top: 8px; }
            </style>
            </head>
            <body>

            """);
        foreach (RatingGroup group in groups)
        {
            page.AppendLine(CultureInfo.InvariantCulture, $"<h2>{Text(group.Name)}</h2><p>{Text(string.Join(", ", group.Added))}</p><div class=\"grid\">");
            foreach (StoreGameDetails details in group.Games)
            {
                string tags = string.Join(", ", details.Game.TagIds.Select(x => tagNames.GetValueOrDefault(x)).OfType<string>().Take(tagsShown));
                page.AppendLine(CultureInfo.InvariantCulture, $"<div class=\"card\" data-key=\"{Text(group.Name)}|{details.Game.AppId}\">");
                page.AppendLine(CultureInfo.InvariantCulture, $"<a href=\"https://store.steampowered.com/app/{details.Game.AppId}/\" target=\"_blank\" rel=\"noreferrer\"><img src=\"{Text(details.HeaderUrl ?? string.Empty)}\" alt=\"\" loading=\"lazy\"><p><b>{Text(details.Game.Name)}</b></p></a>");
                page.AppendLine(CultureInfo.InvariantCulture, $"<p>{Text(details.ShortDescription)}</p><p class=\"tags\">{Text(tags)}</p>");
                page.AppendLine("<div><button data-v=\"y\">Yes</button><button data-v=\"n\">No</button></div></div>");
            }

            page.AppendLine("</div>");
        }

        page.Append("""
            <footer>
            <button id="save">Save Marks</button><button id="copy">Copy Marks</button> <span id="count"></span>
            <textarea id="out" readonly></textarea>
            </footer>
            <script>
            const store = 'steam-curator-rating';
            const marks = JSON.parse(localStorage.getItem(store) || '{}');
            const cards = [...document.querySelectorAll('.card')];
            const text = () => cards.filter(x => marks[x.dataset.key]).map(x => x.dataset.key + '|' + marks[x.dataset.key]).join('\n') + '\n';
            function show() {
                for (const card of cards) {
                    card.classList.toggle('y', marks[card.dataset.key] === 'y');
                    card.classList.toggle('n', marks[card.dataset.key] === 'n');
                }
                document.getElementById('count').textContent = cards.filter(x => marks[x.dataset.key]).length + ' / ' + cards.length;
            }
            for (const card of cards) {
                for (const button of card.querySelectorAll('button')) {
                    button.onclick = () => {
                        const key = card.dataset.key;
                        if (marks[key] === button.dataset.v) { delete marks[key]; } else { marks[key] = button.dataset.v; }
                        localStorage.setItem(store, JSON.stringify(marks));
                        show();
                    };
                }
            }
            document.getElementById('save').onclick = () => {
                const link = document.createElement('a');
                link.href = URL.createObjectURL(new Blob([text()], { type: 'text/plain' }));
                link.download = 'steam-curator-marks.txt';
                link.click();
            };
            document.getElementById('copy').onclick = () => {
                const out = document.getElementById('out');
                out.value = text();
                out.style.display = 'block';
                out.select();
                document.execCommand('copy');
            };
            show();
            </script>
            </body>
            </html>

            """);
        return page.ToString();
    }

    private string Text(string value)
        => WebUtility.HtmlEncode(value);
}
