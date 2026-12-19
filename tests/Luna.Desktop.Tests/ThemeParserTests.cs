using Luna.Desktop.Theme;

namespace Luna.Desktop.Tests;

public class ThemeParserTests
{
    [Fact]
    public void HandlesQuotesCommentsAndFallback()
    {
        var palette = ThemeParser.Parse("""
            background = "#ffffff" # light
            foreground = '#212121'
            accent = #346abc
            """);
        Assert.NotNull(palette);
        Assert.False(palette.Dark);
        Assert.Equal("#346abc", palette.Accent);
        Assert.Equal("#ffffff", palette.Surface);
        Assert.Null(ThemeParser.Parse("accent = broken"));
    }

    [Fact]
    public async Task ReloadsReplacedThemeLink()
    {
        if (!OperatingSystem.IsLinux()) return;
        var root = Directory.CreateTempSubdirectory();
        try
        {
            foreach (var mode in new[] { "dark", "light" })
            {
                var dir = root.CreateSubdirectory(mode);
                File.WriteAllText(Path.Combine(dir.FullName, "colors.toml"),
                    $"mode = \"{mode}\"\nbackground=#112233\nforeground=#eeeeee\naccent=#445566");
            }
            var link = Path.Combine(root.FullName, "theme");
            Directory.CreateSymbolicLink(link, "dark");
            var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var adapter = new OmarchyThemeAdapter(root.FullName);
            Palette? current = null;
            adapter.Start(value =>
            {
                current = value;
                if (value is { Dark: false }) changed.TrySetResult();
            });
            Assert.True(current?.Dark);
            Directory.Delete(link);
            Directory.CreateSymbolicLink(link, "light");
            await changed.Task.WaitAsync(TimeSpan.FromSeconds(6));
        }
        finally { root.Delete(true); }
    }
}
