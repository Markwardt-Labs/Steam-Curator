namespace Markwardt.SteamCurator.Tests;

public sealed class DescriptionParserTests
{
    private readonly string host = "https://shared.akamai.steamstatic.com/";

    [Fact]
    public void HeadingsStylesAndPicturesKeepTheLinesTheStoreGivesThem()
    {
        string clip = $"[img src=\"{host}a.poster.avif\" poster=\"{host}a.poster.avif\" width=\"600\" height=\"338\" webm=\"{host}a.webm\" mp4=\"{host}a.mp4\" fromclient=1][/img]";
        string markup = clip + "\r\n[b]Hades[/b] is [i]good[/i]. \r\n\r\n[h2]ESCAPE[/h2]\r\nRun.\r\nHide.\r\n\r\nStop.\r\n\r\n\r\n"
            + $"[img src=\"{host}b.avif\"][/img]\r\n\r\n[h2]MORE[/h2]\r\n\r\nEnd.";

        Assert.Equal(
            "media a.poster.avif a.mp4 600x338 | '<Bold>Hades</> is <Italic>good</>.' | h2 'ESCAPE' | 'Run.\nHide.\n\nStop.' | break 2 | media b.avif - | h2 'MORE' | break 1 | 'End.'",
            Read(markup));
    }

    [Fact]
    public void FollowsOnlySteamsOwnLinksWhenToldTo()
    {
        string markup = "[url=https://store.steampowered.com/app/1]a[/url] [url=https://steamcommunity.com/b]b[/url] "
            + "[url=https://evilsteampowered.com]c[/url] [url=https://steampowered.com.example.com]d[/url] [url=https://steamcommunity.com@example.com]e[/url]";

        IReadOnlyList<DescriptionBlock> blocks = new DescriptionParser(linksOnlyToSteam: true).Parse(markup);

        DescriptionText text = Assert.IsType<DescriptionText>(Assert.Single(blocks));
        Assert.Equal(
            ["https://store.steampowered.com/app/1", "https://steamcommunity.com/b"],
            text.Spans.Where(x => x.Link is not null).Select(x => x.Link!.AbsoluteUri));
        Assert.Equal("a b c d e", string.Concat(text.Spans.Select(x => x.Text)));
    }

    [Fact]
    public void ReadsParagraphsAndLists()
    {
        string markup = $"[h2]A[/h2][p][img src=\"{host}i.avif\" width=\"777\" height=\"126\"][/img][b]Name[/b] - Text. [/p][p align=\"center\"]Middle[/p][p][/p]"
            + "[list][*][p]One [/p][/*][*][p]Two[/p][/*][/list]\r\n[olist]\r\n[*]First\r\n[*]Second\r\n[/olist]";

        Assert.Equal(
            "h2 'A' | Paragraph[media i.avif - 777x126 | '<Bold>Name</> - Text.'] | ^Paragraph[^'Middle'] | Paragraph[] | list[(Paragraph['One']) (Paragraph['Two'])] | olist[('First') ('Second')]",
            Read(markup));
    }

    [Fact]
    public void ReadsTheRestOfTheStoresTagsAndKeepsWhatIsNotOne()
    {
        string markup = "[table]\r\n[tr][th]Name[/th][td][strike]old[/strike][/td][/tr]\r\n[/table][quote=Ann]Great[/quote][code][b]raw[/b][/code][hr]"
            + "\\[b] to [E] use &quot;it&quot; [u]now[/u][br][url=https://example.com/a]site[/url] [url=file:///etc/passwd]no[/url] [spoiler]end[/spoiler][noparse][i][/noparse]";

        Assert.Equal(
            "table[*'Name' ; '<Strikethrough>old</>'] | Quote by Ann['Great'] | Code['[b]raw[/b]'] | rule | "
            + "'[b] to [E] use \"it\" <Underline>now</>\n<None https://example.com/a>site</> no <Spoiler>end</>[i]'",
            Read(markup));
    }

    [Fact]
    public void OnlySteamsOwnServersAreAskedForPictures()
    {
        string markup = "[img]https://example.com/a.png[/img][img src=\"file:///etc/passwd\"][/img][img src=\"http://shared.steamstatic.com/a.png\"][/img]"
            + "[img src=\"{STEAM_APP_IMAGE}/a.png\"][/img][img src=\"https://steamstatic.com.example.com/a.png\"][/img][img]https://clan.akamai.steamstatic.com/c.png[/img]"
            + $"[img src=\"{host}b.jpg\" mp4=\"https://example.com/a.mp4\"][/img]";

        Assert.Equal("media c.png - | media b.jpg - same line", Read(markup));
    }

    [Fact]
    public void PicturesShareALineOnlyWhenNothingSeparatesThem()
    {
        string markup = $"[img]{host}a.png[/img][img]{host}b.png[/img]\r\n[img]{host}c.png[/img]";

        Assert.Equal("media a.png - | media b.png - same line | media c.png -", Read(markup));
    }

    [Fact]
    public void BadlyNestedAndUnclosedTagsLoseNothing()
    {
        Assert.Equal("'<Bold>open</>' | list[('<Bold>item</>')]", Read("[b]open [/h2] [list][*]item[/i][/p]"));
        Assert.Equal("'• loose' | 'cell'", Read("[*]loose[/list][td]cell"));
        Assert.Equal("table['a']", Read("[table][td]a"));
        Assert.Empty(Read("  \r\n"));
        Assert.Equal("'[img'", Read("[img"));
    }

    [Fact]
    public void NestingIsLimited()
    {
        IReadOnlyList<DescriptionBlock> blocks = new DescriptionParser().Parse(string.Concat(Enumerable.Repeat("[quote]", 10000)) + "deep");

        int depth = 0;
        while (blocks.Single() is DescriptionGroup group)
        {
            blocks = group.Blocks;
            depth++;
        }

        Assert.InRange(depth, 1, 32);
        Assert.IsType<DescriptionText>(blocks.Single());
    }

    private string Read(string markup)
        => Outline(new DescriptionParser().Parse(markup));

    private string Outline(IEnumerable<DescriptionBlock> blocks)
        => string.Join(" | ", blocks.Select(x => (x.IsCentered ? "^" : string.Empty) + Outline(x)));

    private string Outline(DescriptionBlock block)
        => block switch
        {
            DescriptionText text => (text.Heading > 0 ? $"h{text.Heading} " : string.Empty) + $"'{string.Concat(text.Spans.Select(Outline))}'",
            DescriptionBreak gap => $"break {gap.Lines}",
            DescriptionMedia media => $"media {Name(media.ImageUrl)} {Name(media.VideoUrl)}"
                + (media.Width is int width ? $" {width}x{media.Height}" : string.Empty) + (media.StartsLine ? string.Empty : " same line"),
            DescriptionGroup group => $"{group.Kind}{(group.Author is null ? string.Empty : $" by {group.Author}")}[{Outline(group.Blocks)}]",
            DescriptionList list => $"{(list.IsOrdered ? "olist" : "list")}[{string.Join(' ', list.Items.Select(x => $"({Outline(x)})"))}]",
            DescriptionTable table => $"table[{string.Join(" / ", table.Rows.Select(row => string.Join(" ; ", row.Select(x => (x.IsHeader ? "*" : string.Empty) + Outline(x.Blocks)))))}]",
            _ => "rule"
        };

    private string Outline(DescriptionSpan span)
        => span is { Styles: DescriptionStyles.None, Link: null }
            ? span.Text
            : $"<{span.Styles}{(span.Link is null ? string.Empty : $" {span.Link}")}>{span.Text}</>";

    private string Name(string? url)
        => url?.Split('/')[^1] ?? "-";
}
