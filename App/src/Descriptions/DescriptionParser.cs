namespace Markwardt.SteamCurator;

/// <summary>Reads the markup Steam writes descriptions in.</summary>
internal interface IDescriptionParser
{
    /// <summary>Reads a description. Anything not understood is kept as text, so that nothing written is lost.</summary>
    /// <param name="markup">The description with the store's tags.</param>
    /// <returns>The parts of the description, from first to last.</returns>
    IReadOnlyList<DescriptionBlock> Parse(string markup);
}

/// <inheritdoc />
/// <param name="linksOnlyToSteam">Whether only links to Steam's own sites can be followed, for what any user may have written.</param>
internal sealed class DescriptionParser(bool linksOnlyToSteam = false) : IDescriptionParser
{
    // An escaped character, a tag with whatever it is given, or the end of a line.
    private readonly Regex token = new(
        """\\(?<escaped>[\[\]\\])|\[(?<close>/)?(?<name>\*|[a-z][a-z0-9]*)(?<rest>[=\s](?:"[^"]*"|[^\]"])*)?\]|(?<line>\r?\n)""",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly Regex attribute = new("""(?<key>[\w-]+)=(?:"(?<quoted>[^"]*)"|(?<bare>\S+))""", RegexOptions.Compiled);
    private readonly Regex youTube = new("^[A-Za-z0-9_-]+", RegexOptions.Compiled);
    private readonly string[] steamSites = ["steampowered.com", "steamcommunity.com"];

    // Tags that style what is shown elsewhere but add nothing here; what is inside them stays.
    private readonly HashSet<string> ignored = new(StringComparer.OrdinalIgnoreCase) { "color", "size", "expand", "dynamiclink" };

    /// <inheritdoc />
    public IReadOnlyList<DescriptionBlock> Parse(string markup)
    {
        Reading reading = new();
        int end = 0;
        for (Match match = token.Match(markup); match.Success; match = token.Match(markup, end))
        {
            reading.Text(markup[end..match.Index]);
            end = match.Index + match.Length;
            if (match.Groups["escaped"].Success)
            {
                reading.Text(match.Groups["escaped"].Value);
            }
            else if (match.Groups["line"].Success)
            {
                reading.EndLine();
            }
            else
            {
                end = Apply(reading, markup, match, end);
            }
        }

        reading.Text(markup[end..]);
        return reading.Finish();
    }

    // Returns where reading goes on, which is later than the tag for those whose contents are taken with them.
    private int Apply(Reading reading, string markup, Match tag, int end)
    {
        string name = tag.Groups["name"].Value.ToLowerInvariant();
        string rest = tag.Groups["rest"].Value;
        bool isClosing = tag.Groups["close"].Success;
        DescriptionStyles style = name switch
        {
            "b" => DescriptionStyles.Bold,
            "i" => DescriptionStyles.Italic,
            "u" => DescriptionStyles.Underline,
            "s" or "strike" => DescriptionStyles.Strikethrough,
            "spoiler" => DescriptionStyles.Spoiler,
            _ => DescriptionStyles.None
        };
        if (style != DescriptionStyles.None)
        {
            reading.Style(style, isClosing);
            return end;
        }

        switch (name)
        {
            case "p" or "h1" or "h2" or "h3" or "list" or "olist" or "quote" or "table" or "tr" or "th" or "td" or "center":
                if (isClosing)
                {
                    reading.Close(name);
                }
                else
                {
                    reading.Open(name, name == "center" || Attribute(rest, "align") == "center", name == "quote" ? Value(rest) : null);
                }

                break;
            case "*":
                if (isClosing)
                {
                    reading.Close(name);
                }
                else
                {
                    reading.OpenItem();
                }

                break;
            case "url":
                reading.Link(isClosing ? null : Address(Value(rest)), isClosing);
                break;
            case "br":
                reading.EndLine();
                break;
            case "hr":
                if (!isClosing)
                {
                    reading.Block(new DescriptionRule());
                }

                break;
            case "img" or "video" when !isClosing:
                (string body, int after) = Contents(markup, name, end);
                if (Picture(rest, body) is DescriptionMedia media)
                {
                    reading.Media(media);
                }

                return after;
            case "code" when !isClosing:
                (string code, int past) = Contents(markup, name, end);
                reading.Code(WebUtility.HtmlDecode(code.ReplaceLineEndings("\n").Trim('\n')));
                return past;
            case "noparse" when !isClosing:
                (string literal, int beyond) = Contents(markup, name, end);
                reading.Text(literal.ReplaceLineEndings("\n"));
                return beyond;
            case "previewyoutube" when !isClosing:
                // The store embeds a player, in place of which the video is linked to.
                Match id = youTube.Match(rest.TrimStart('='));
                if (id.Success)
                {
                    reading.Link(new($"https://www.youtube.com/watch?v={id.Value}"), false);
                    reading.Text("Watch on YouTube");
                    reading.Link(null, true);
                }

                return Contents(markup, name, end).After;
            case "img" or "video" or "code" or "noparse" or "previewyoutube":
                break;
            default:
                if (!ignored.Contains(name))
                {
                    reading.Text(tag.Value);
                }

                break;
        }

        return end;
    }

    // Everything up to a tag's end, which nothing in between is read as.
    private (string Body, int After) Contents(string markup, string name, int start)
    {
        string closing = $"[/{name}]";
        int found = markup.IndexOf(closing, start, StringComparison.OrdinalIgnoreCase);
        return found < 0 ? (string.Empty, start) : (markup[start..found], found + closing.Length);
    }

    private DescriptionMedia? Picture(string rest, string body)
    {
        string? image = Source(Attribute(rest, "poster")) ?? Source(Attribute(rest, "src") ?? body.Trim());
        string? video = Source(Attribute(rest, "mp4")) ?? Source(Attribute(rest, "webm"));
        return image is null && video is null
            ? null
            : new() { ImageUrl = image, VideoUrl = video, Width = Size(Attribute(rest, "width")), Height = Size(Attribute(rest, "height")) };
    }

    // Only Steam's own servers are asked, so that reading a description tells nobody else, and no file is opened.
    private string? Source(string? url)
        => Uri.TryCreate(url, UriKind.Absolute, out Uri? address) && address.Scheme == Uri.UriSchemeHttps
            && address.Host.EndsWith(".steamstatic.com", StringComparison.OrdinalIgnoreCase)
            ? address.AbsoluteUri
            : null;

    private Uri? Address(string? url)
        => Uri.TryCreate(url, UriKind.Absolute, out Uri? address) && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp)
            && (!linksOnlyToSteam || IsSteam(address.IdnHost))
            ? address
            : null;

    private bool IsSteam(string host)
        => steamSites.Any(x => host.Equals(x, StringComparison.OrdinalIgnoreCase) || host.EndsWith($".{x}", StringComparison.OrdinalIgnoreCase));

    private int? Size(string? value)
        => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int size) && size > 0 ? size : null;

    private string? Attribute(string rest, string key)
        => attribute.Matches(rest)
            .Where(x => x.Groups["key"].Value.Equals(key, StringComparison.OrdinalIgnoreCase))
            .Select(x => x.Groups["quoted"].Success ? x.Groups["quoted"].Value : x.Groups["bare"].Value)
            .FirstOrDefault();

    // What follows the equals sign of a tag like [url=...].
    private string? Value(string rest)
        => rest.StartsWith('=') ? rest[1..].Trim().Trim('"') : null;

    // The tags that are open and what has been read inside them.
    private sealed class Reading
    {
        private readonly List<Container> open = [new(string.Empty)];
        private readonly List<DescriptionStyles> styles = [];
        private readonly List<Uri?> links = [];
        private readonly int deepest = 32;

        private Container Current => open[^1];

        public void Text(string text)
        {
            if (text.Length == 0 || (Current.Spans.Count == 0 && string.IsNullOrWhiteSpace(text.Replace('\u00a0', '_'))))
            {
                return;
            }

            Content();
            Current.Add(new()
            {
                Text = WebUtility.HtmlDecode(text),
                Styles = styles.Aggregate(DescriptionStyles.None, (all, x) => all | x),
                Link = links.LastOrDefault()
            });
            Current.Last = Part.Text;
            Current.Breaks = 0;
        }

        public void EndLine()
            => Current.Breaks++;

        public void Style(DescriptionStyles style, bool isClosing)
        {
            if (isClosing)
            {
                int index = styles.LastIndexOf(style);
                if (index >= 0)
                {
                    styles.RemoveAt(index);
                }
            }
            else
            {
                styles.Add(style);
            }
        }

        public void Link(Uri? address, bool isClosing)
        {
            if (!isClosing)
            {
                links.Add(address);
            }
            else if (links.Count > 0)
            {
                links.RemoveAt(links.Count - 1);
            }
        }

        public void Media(DescriptionMedia media)
        {
            bool follows = Current is { Last: Part.Media, Breaks: 0 };

            // A picture takes lines of its own, after any empty ones.
            Current.Flush();
            Gap();
            Current.Blocks.Add(media with { StartsLine = !follows, IsCentered = Current.IsCentered });
            Current.Last = Part.Media;
            Current.Breaks = 0;
        }

        public void Block(DescriptionBlock block)
        {
            Separate();
            Current.Blocks.Add(block);
        }

        public void Code(string code)
        {
            if (code.Length > 0)
            {
                Block(new DescriptionGroup { Kind = DescriptionGroupKind.Code, Blocks = [new DescriptionText { Spans = [new() { Text = code }] }] });
            }
        }

        public void Open(string tag, bool isCentered, string? author)
        {
            Separate();

            // Showing the parts walks into each other, so a description nested without end must not run out of stack.
            if (open.Count > deepest)
            {
                return;
            }

            open.Add(new(tag)
            {
                Heading = tag is ['h', char level] ? level - '0' : Current.Heading,
                IsCentered = isCentered || Current.IsCentered,
                Author = author
            });
        }

        public void OpenItem()
        {
            // An item need not be closed before the next one.
            int list = open.FindLastIndex(x => x.Tag is "list" or "olist");
            if (list < 0)
            {
                Text("• ");
                return;
            }

            CloseFrom(list + 1);
            Open("*", false, null);
        }

        public void Close(string tag)
        {
            int index = open.FindLastIndex(x => x.Tag == tag);
            if (index > 0)
            {
                CloseFrom(index);
            }
        }

        public IReadOnlyList<DescriptionBlock> Finish()
        {
            CloseFrom(1);
            Current.Flush();
            return Current.Blocks;
        }

        // Line ends before text are lines of the run it continues, or else empty lines after what came before.
        private void Content()
        {
            if (Current.Spans.Count > 0 && Current.Last == Part.Text)
            {
                if (Current.Breaks > 0)
                {
                    Current.Add(new() { Text = new('\n', Current.Breaks) });
                }
            }
            else
            {
                Gap();
            }
        }

        // Something that takes lines of its own follows text and pictures directly, as on the store.
        private void Separate()
        {
            Current.Flush();
            if (Current.Last == Part.Block)
            {
                Gap();
            }

            Current.Last = Part.Block;
            Current.Breaks = 0;
        }

        // The first line end only finishes the line before.
        private void Gap()
        {
            if (Current.Last != Part.None && Current.Breaks > 1)
            {
                Current.Blocks.Add(new DescriptionBreak { Lines = Current.Breaks - 1 });
            }
        }

        private void CloseFrom(int index)
        {
            while (open.Count > index)
            {
                Container closed = Current;
                closed.Flush();
                open.RemoveAt(open.Count - 1);
                Place(closed);
            }
        }

        private void Place(Container closed)
        {
            switch (closed.Tag)
            {
                case "p":
                    Current.Blocks.Add(new DescriptionGroup { Kind = DescriptionGroupKind.Paragraph, Blocks = closed.Blocks, IsCentered = closed.IsCentered });
                    break;
                case "quote":
                    Current.Blocks.Add(new DescriptionGroup { Kind = DescriptionGroupKind.Quote, Blocks = closed.Blocks, Author = closed.Author });
                    break;
                case "list" or "olist":
                    // Whatever was written outside the items is not lost, but shown as an item of its own.
                    if (closed.Blocks.Any(x => x is not DescriptionBreak))
                    {
                        closed.Items.Add(closed.Blocks);
                    }

                    if (closed.Items.Count > 0)
                    {
                        Current.Blocks.Add(new DescriptionList { IsOrdered = closed.Tag == "olist", Items = closed.Items });
                    }

                    break;
                case "*":
                    Current.Items.Add(closed.Blocks);
                    break;
                case "th" or "td" when Current.Tag is "tr" or "table":
                    Current.Cells.Add(new() { IsHeader = closed.Tag == "th", Blocks = closed.Blocks });
                    break;
                case "tr" when Current.Tag is "table":
                    if (closed.Cells.Count > 0)
                    {
                        Current.Rows.Add(closed.Cells);
                    }

                    Current.Blocks.AddRange(closed.Blocks.Where(x => x is not DescriptionBreak));
                    break;
                case "table":
                    if (closed.Cells.Count > 0)
                    {
                        closed.Rows.Add(closed.Cells);
                    }

                    if (closed.Rows.Count > 0)
                    {
                        Current.Blocks.Add(new DescriptionTable { Rows = closed.Rows });
                    }

                    Current.Blocks.AddRange(closed.Blocks);
                    break;
                default:
                    // Headings and centering only change how the parts inside them look, and a row or cell that is in
                    // no table is just its contents.
                    Current.Blocks.AddRange(closed.Blocks);
                    break;
            }

            // Line ends after this are counted anew.
            Current.Last = Part.Block;
            Current.Breaks = 0;
        }

        private enum Part
        {
            None,
            Text,
            Media,
            Block
        }

        private sealed class Container(string tag)
        {
            public string Tag => tag;

            public int Heading { get; init; }

            public bool IsCentered { get; init; }

            public string? Author { get; init; }

            public Part Last { get; set; }

            public int Breaks { get; set; }

            public List<DescriptionBlock> Blocks { get; } = [];

            public List<DescriptionSpan> Spans { get; } = [];

            public List<IReadOnlyList<DescriptionBlock>> Items { get; } = [];

            public List<DescriptionCell> Cells { get; } = [];

            public List<IReadOnlyList<DescriptionCell>> Rows { get; } = [];

            public void Add(DescriptionSpan span)
            {
                if (Spans.Count > 0 && Spans[^1].Styles == span.Styles && Spans[^1].Link == span.Link)
                {
                    Spans[^1] = span with { Text = Spans[^1].Text + span.Text };
                }
                else
                {
                    Spans.Add(span);
                }
            }

            public void Flush()
            {
                // As in a web page, spaces at the ends of a run of text take no room.
                if (Spans.Count > 0)
                {
                    Spans[0] = Spans[0] with { Text = Spans[0].Text.TrimStart(' ', '\t') };
                    Spans[^1] = Spans[^1] with { Text = Spans[^1].Text.TrimEnd(' ', '\t') };
                    List<DescriptionSpan> spans = Spans.Where(x => x.Text.Length > 0).ToList();
                    if (spans.Count > 0)
                    {
                        Blocks.Add(new DescriptionText { Spans = spans, Heading = Heading, IsCentered = IsCentered });
                    }

                    Spans.Clear();
                }
            }
        }
    }
}
