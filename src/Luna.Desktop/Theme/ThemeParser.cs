using System.Text.RegularExpressions;

namespace Luna.Desktop.Theme;

public sealed record Palette(bool Dark, string Background, string Surface, string Foreground,
    string Accent, string Selection, string Border, string Added, string Removed);

public static class ThemeParser
{
    // Only read the flat color assignments used by Omarchy.
    private static readonly Regex Assignment = new(
        """^\s*(\w+)\s*=\s*(["']?)(#[a-fA-F0-9]{6}|dark|light)\2\s*(?:#.*)?$""");

    public static Palette? Parse(string text)
    {
        var colors = new Dictionary<string, string>();
        foreach (var line in text.Split('\n'))
        {
            var match = Assignment.Match(line);
            if (match.Success && match.Groups[3].Value.StartsWith('#'))
                colors[match.Groups[1].Value] = match.Groups[3].Value;
            else if (match.Success && match.Groups[1].Value == "mode")
                colors["mode"] = match.Groups[3].Value;
        }
        if (!colors.TryGetValue("background", out var bg) ||
            !colors.TryGetValue("foreground", out var fg) ||
            !colors.TryGetValue("accent", out var accent)) return null;

        var dark = colors.TryGetValue("mode", out var mode) ? mode == "dark" :
            299 * Convert.ToInt32(bg[1..3], 16) + 587 * Convert.ToInt32(bg[3..5], 16)
                + 114 * Convert.ToInt32(bg[5..7], 16) < 128000;
        return new(dark, bg, colors.GetValueOrDefault("lighter_background", bg), fg,
            accent, colors.GetValueOrDefault("selection", bg), colors.GetValueOrDefault("muted", fg),
            colors.GetValueOrDefault("green", fg), colors.GetValueOrDefault("red", fg));
    }
}
