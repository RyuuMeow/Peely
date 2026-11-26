using Tomlyn;
using Tomlyn.Model;

namespace Peely;

public record Look(string Paper, string Ink, string Font, double Width, double Height, double Padding, string? Header = null);
public record Theme(string Id, string Name, Look Look);
public class Palette
{
    internal const string LightStarter = """
        # Themes inherit defaults. Sizes are in logical pixels. Set header to override the tinted drag strip.
        [defaults]
        paper = "#F1E8CF"
        ink = "#443D30"
        font = "Segoe UI Variable Text, Microsoft JhengHei UI"
        paper_size = { width = 240, height = 220 }
        padding = 16

        [themes.butter]
        name = "Parchment"

        [themes.mist]
        name = "Harbor"
        paper = "#DBE6EB"
        ink = "#344753"

        [themes.sage]
        name = "Lichen"
        paper = "#DEE6D9"
        ink = "#35463B"

        [themes.ash]
        name = "Pebble"
        paper = "#E6E1DB"
        ink = "#49423F"
        """;
    internal static readonly (string Id, string Toml)[] DarkThemes =
    {
        ("graphite", """
        [themes.graphite]
        name = "Graphite"
        paper = "#343638"
        ink = "#EFEEE8"
        header = "#303234"
        """),
        ("ember", """
        [themes.ember]
        name = "Ember"
        paper = "#373230"
        ink = "#F3B78A"
        header = "#322D2B"
        """),
        ("midnight", """
        [themes.midnight]
        name = "Midnight"
        paper = "#29333E"
        ink = "#C7D8E9"
        header = "#252F39"
        """),
        ("evergreen", """
        [themes.evergreen]
        name = "Evergreen"
        paper = "#293732"
        ink = "#E4D6AC"
        header = "#25312D"
        """)
    };
    public static readonly string Starter = LightStarter + "\n\n" + string.Join("\n\n", DarkThemes.Select(t => t.Toml));
    internal static string AddMissingDarkThemes(string current)
    {
        var existing = Read(current);
        var missing = DarkThemes.Where(t => !existing.ContainsKey(t.Id)).Select(t => t.Toml).ToArray();
        if (missing.Length == 0) return current;
        var updated = current.TrimEnd() + "\n\n" + string.Join("\n\n", missing) + "\n";
        Read(updated);
        return updated;
    }
    public static Dictionary<string, Theme> Read(string input)
    {
        var root = Toml.ToModel(input);
        var basis = Apply((TomlTable)root["defaults"], new("#F1E8CF", "#443D30", "Segoe UI Variable Text, Microsoft JhengHei UI", 240, 220, 16));
        var result = new Dictionary<string, Theme>();
        foreach (var (id, value) in (TomlTable)root["themes"])
        {
            var t = (TomlTable)value;
            try { result.Add(id, new(id, (string)t["name"], Apply(t, basis))); }
            catch (Exception e) { throw new FormatException($"themes.{id} - {e.Message}", e); }
        }
        if (result.Count == 0) throw new FormatException("Define at least one theme.");
        return result;
    }
    static Look Apply(TomlTable t, Look b)
    {
        string Str(string key, string fallback) => t.TryGetValue(key, out var v) ? (string)v : fallback;
        static double Number(TomlTable t, string key, double fallback) => t.TryGetValue(key, out var v)
            ? v is long or double ? Convert.ToDouble(v) : throw new FormatException(key) : fallback;
        var size = t.TryGetValue("paper_size", out var s) ? (TomlTable)s : new();
        var l = new Look(Str("paper", b.Paper), Str("ink", b.Ink), Str("font", b.Font),
            Number(size, "width", b.Width), Number(size, "height", b.Height), Number(t, "padding", b.Padding), t.TryGetValue("header", out var header) ? (string)header : b.Header);
        foreach (var c in new[] { l.Paper, l.Ink, l.Header ?? l.Paper })
            if (!System.Text.RegularExpressions.Regex.IsMatch(c, "^#[0-9a-fA-F]{6}$")) throw new FormatException($"Invalid color {c}");
        if (string.IsNullOrWhiteSpace(l.Font) || !(l.Padding >= 0 && l.Width - 2 * l.Padding >= 32 && l.Height - 2 * l.Padding >= 40 && l.Width <= 4096 && l.Height <= 4096))
            throw new FormatException("Check font, paper_size and padding.");
        return l;
    }
}
