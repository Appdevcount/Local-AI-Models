using System.Text;

namespace AgentUi;

/// <summary>A two-row block font for titles.</summary>
internal static class BlockFont
{
    private static readonly Dictionary<char, (string Top, string Bottom)> Letters = new()
    {
        ['A'] = ("▄▀█", "█▀█"), ['B'] = ("█▄▄", "█▄█"), ['C'] = ("█▀▀", "█▄▄"), ['D'] = ("█▀▄", "█▄▀"),
        ['E'] = ("█▀▀", "██▄"), ['F'] = ("█▀▀", "█▀ "), ['G'] = ("█▀▀", "█▄█"), ['H'] = ("█ █", "█▀█"),
        ['I'] = ("█", "█"), ['J'] = ("  █", "█▄█"), ['K'] = ("█▄▀", "█ █"), ['L'] = ("█  ", "█▄▄"),
        ['M'] = ("█▀▄▀█", "█ ▀ █"), ['N'] = ("█▄ █", "█ ▀█"), ['O'] = ("█▀█", "█▄█"), ['P'] = ("█▀█", "█▀▀"),
        ['Q'] = ("█▀█", "▀▀█"), ['R'] = ("█▀█", "█▀▄"), ['S'] = ("█▀", "▄█"), ['T'] = ("▀█▀", " █ "),
        ['U'] = ("█ █", "█▄█"), ['V'] = ("█ █", "▀▄▀"), ['W'] = ("█ █ █", "▀▄▀▄▀"), ['X'] = ("▀▄▀", "█ █"),
        ['Y'] = ("█▄█", " █ "), ['Z'] = ("▀█", "█▄"),
        ['0'] = ("█▀█", "█▄█"), ['1'] = ("▄█", " █"), ['2'] = ("▀█", "█▄"), ['3'] = ("▀▀█", "▄██"),
        ['4'] = ("█ █", "▀▀█"), ['5'] = ("█▀", "▄█"), ['6'] = ("█▄▄", "█▄█"), ['7'] = ("▀▀█", "  █"),
        ['8'] = ("███", "█▄█"), ['9'] = ("█▀█", "▀▀█"), [' '] = ("  ", "  "), ['-'] = ("▄▄", "  "),
    };

    /// <summary>The title as two rows, or null if it has a character the font lacks.</summary>
    public static (string Top, string Bottom)? Render(string title)
    {
        var top = new StringBuilder();
        var bottom = new StringBuilder();
        foreach (var c in title.Trim().ToUpperInvariant())
        {
            if (!Letters.TryGetValue(c, out var letter))
                return null;
            top.Append(letter.Top).Append(' ');
            bottom.Append(letter.Bottom).Append(' ');
        }
        return top.Length == 0 ? null : (top.ToString().TrimEnd(), bottom.ToString().TrimEnd());
    }
}
