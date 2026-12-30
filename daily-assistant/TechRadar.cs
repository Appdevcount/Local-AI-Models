using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace DailyAssistant;

public sealed record NewsItem(string Source, string Title, string Link, DateTimeOffset Published, string Summary);

/// <summary>
/// Reads public news feeds and shows what matches your keywords, in the publisher's words.
/// With --ai the model adds its own view, which can be wrong.
/// </summary>
public static partial class TechRadar
{
    private const int MaxSummaryChars = 1500;

    private const string Instructions =
        "You brief a .NET and Azure technical architect. In at most two short sentences, say what is new " +
        "and why it matters to an architect. Use only the text given. No preamble and no headings.";

    private static string SeenPath => Path.Combine(Config.Folder, "radar-seen.txt");

    /// <summary>Reads both RSS and Atom feeds.</summary>
    public static IEnumerable<NewsItem> Parse(Stream feed)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore };
        using var reader = XmlReader.Create(feed, settings);
        var root = XDocument.Load(reader).Root!;
        var channel = root.Elements().FirstOrDefault(e => e.Name.LocalName == "channel") ?? root;
        var source = Clean(Child(channel, "title"));

        foreach (var item in channel.Elements().Where(e => e.Name.LocalName is "item" or "entry"))
        {
            var link = Child(item, "link");
            if (link.Length == 0)  // Atom keeps the address in an attribute
                link = item.Elements().FirstOrDefault(e => e.Name.LocalName == "link")?.Attribute("href")?.Value ?? "";

            var date = new[] { "pubDate", "published", "updated" }.Select(n => Child(item, n)).FirstOrDefault(d => d.Length > 0);
            if (!DateTimeOffset.TryParse(date, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var published)
                || !Uri.TryCreate(link.Trim(), UriKind.Absolute, out var address)
                || address.Scheme is not ("http" or "https"))
                continue;

            var summary = Clean(Child(item, "description") is { Length: > 0 } d ? d : Child(item, "summary"));
            yield return new NewsItem(source, Clean(Child(item, "title")), address.AbsoluteUri, published,
                summary.Length > MaxSummaryChars ? summary[..MaxSummaryChars] : summary);
        }
    }

    /// <summary>Best keyword matches first, with no single feed taking over.</summary>
    public static List<NewsItem> Pick(IEnumerable<NewsItem> items, IReadOnlyList<string> keywords,
        DateTimeOffset since, IReadOnlySet<string> seen, int top)
    {
        // Whole words only, so "AI" does not match "email".
        var patterns = keywords.Select(k => new Regex($@"(?<!\w){Regex.Escape(k)}(?!\w)", RegexOptions.IgnoreCase)).ToList();
        var perSource = Math.Max(2, (top + 2) / 3);

        return items.Where(i => i.Published >= since && !seen.Contains(i.Link))
            .DistinctBy(i => i.Link)
            .Select(i => (Item: i, Score: patterns.Sum(p => (p.IsMatch(i.Title) ? 2 : 0) + (p.IsMatch(i.Summary) ? 1 : 0))))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score).ThenByDescending(x => x.Item.Published)
            .GroupBy(x => x.Item.Source)
            .SelectMany(group => group.Take(perSource))
            .OrderByDescending(x => x.Score).ThenByDescending(x => x.Item.Published)
            .Take(top)
            .Select(x => x.Item)
            .ToList();
    }

    public static async Task RunAsync(Config config, Writer? writer, int days, int top, bool includeSeen)
    {
        Console.WriteLine($"Reading {config.Feeds.Count} feeds...");
        var items = (await FetchAsync(config.Feeds)).ToList();
        var seen = !includeSeen && File.Exists(SeenPath) ? File.ReadAllLines(SeenPath).ToHashSet() : [];
        var picked = Pick(items, config.Keywords, DateTimeOffset.Now.AddDays(-days), seen, top);

        if (picked.Count == 0)
        {
            Console.WriteLine($"Nothing new in the last {days} days. Try --days 30, or --all to include items already shown.");
            return;
        }

        var draft = new StringBuilder($"# Tech radar, {DateTime.Today.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}\n");
        foreach (var item in picked)
        {
            var header = $"\n## {item.Title}\n{item.Source}, {item.Published.ToString("d MMM", CultureInfo.InvariantCulture)}\n{item.Link}\n{Excerpt(item.Summary)}";
            Console.WriteLine(header);
            draft.AppendLine(header);
            if (writer is null)
                continue;

            var input = $"Title: {item.Title}\nText: {item.Summary}";
            Console.Write("Model's take: ");
            var take = await writer.AskAsync(Instructions, input, 120);
            Writer.WarnAboutNewNumbers(input, take);
            draft.AppendLine($"Model's take (check the link): {take}");
        }

        Console.WriteLine($"\nSaved: {Drafts.Save($"radar-{DateTime.Today:yyyy-MM-dd}", draft.ToString())}");
        File.AppendAllLines(SeenPath, picked.Select(i => i.Link));
    }

    /// <summary>The publisher's own opening sentences, so nothing is paraphrased.</summary>
    public static string Excerpt(string summary)
    {
        const int Max = 300;
        summary = BlogFooter().Replace(summary, "").Trim();

        // Some feeds cut their text mid-word, so always stop at the end of a sentence.
        for (var i = Math.Min(Max, summary.Length) - 1; i > 60; i--)
            if (summary[i] is '.' or '!' or '?' && (i + 1 == summary.Length || char.IsWhiteSpace(summary[i + 1])))
                return summary[..(i + 1)];

        return summary.Length <= Max ? summary : summary[..Max].TrimEnd() + "...";
    }

    // Only the feed addresses are requested: nothing about you or your notes is sent.
    private static async Task<IEnumerable<NewsItem>> FetchAsync(IReadOnlyList<string> feeds)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = 5_000_000 };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("feed-reader/1.0");

        var results = await Task.WhenAll(feeds.Select(async url =>
        {
            try
            {
                using var stream = new MemoryStream(await http.GetByteArrayAsync(url));
                return Parse(stream).ToList();
            }
            catch (Exception error)
            {
                Console.Error.WriteLine($"Skipped feed {url}: {error.Message}");
                return [];
            }
        }));
        return results.SelectMany(r => r);
    }

    private static string Child(XElement element, string name) =>
        element.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim() ?? "";

    // Feed text is untrusted: drop markup and control characters before showing it.
    private static string Clean(string html) =>
        Spaces().Replace(Control().Replace(WebUtility.HtmlDecode(Tags().Replace(html, " ")), " "), " ").Trim();

    [GeneratedRegex(@"The post .+ appeared first on .+$")]
    private static partial Regex BlogFooter();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\p{Cc}")]
    private static partial Regex Control();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
