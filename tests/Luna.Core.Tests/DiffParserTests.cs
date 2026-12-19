using Luna.Core.Review;

namespace Luna.Core.Tests;

public class DiffParserTests
{
    [Fact]
    public void HandlesRenamesBinaryAndIndependentHunkOffsets()
    {
        var files = DiffParser.Parse("""
            diff --git a/old file b/new file
            rename from old file
            rename to new file
            --- a/old file
            +++ b/new file
            @@ -4,2 +6,2 @@
             context
            --- text
            +++ text
            @@ -21,0 +24 @@
            +line
            diff --git a/icon.png b/icon.png
            Binary files a/icon.png and b/icon.png differ
            """);
        Assert.Equal(2, files.Length);
        Assert.True(files[1].Binary);
        Assert.False(files[0].Incomplete);
        Assert.Equal("old file", files[0].PreviousPath);
        Assert.Equal("new file", files[0].Path);
        var lines = files[0].Lines;
        Assert.Equal(5, lines[^4].OldLine);
        Assert.True(lines[^4].Anchor(files[0].Path)!.IsLeft);
        Assert.Equal(7, lines[^3].NewLine);
        Assert.Equal(24, lines[^1].NewLine);
        Assert.Null(lines[^2].Anchor(files[0].Path));
    }

    [Fact]
    public void PreservesLargeLinesAndReportsMissingContent()
    {
        var content = new string('x', 100000);
        var file = Assert.Single(DiffParser.Parse("""
            diff --git a/file b/file
            +++ "b/\303\251.cs"
            @@ -0,0 +1,2 @@
            """ + "\n+" + content));
        Assert.Equal("é.cs", file.Path);
        Assert.Equal("+" + content, file.Lines[^1].Text);
        Assert.True(file.Incomplete);
    }
}
