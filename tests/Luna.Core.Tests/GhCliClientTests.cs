using Luna.Core.GitHub;
using Luna.Core.Models;
using Luna.Core.Process;

namespace Luna.Core.Tests;

public class GhCliClientTests
{
    private const string View = """
        {"state":"OPEN","headRefOid":"abc","baseRefName":"main","baseRefOid":"123",
         "changedFiles":1,"author":{"login":"alex"},"body":"example"}
        """;
    private const string Diff = "diff --git a/foo b/foo\n@@ -3 +3 @@\n-old\n+new";
    private static readonly PullRequestItem Item = new(7, "Title", "abc", default);

    [Fact]
    public async Task ValidatesTargetSortsAndChecksSnapshot()
    {
        var commands = new List<string[]>();
        var client = new GhCliClient((args, _) =>
        {
            commands.Add(args);
            var text = args[1] switch
            {
                "list" => """
                    [{"number":2,"title":"Older","updatedAt":"2026-01-01T10:00:00Z","headRefOid":"old"},
                     {"number":7,"title":"Title","updatedAt":"2026-01-02T10:00:00Z","headRefOid":"abc","isDraft":true}]
                    """,
                "view" => View,
                "diff" => Diff,
                _ => throw new InvalidOperationException()
            };
            return Task.FromResult(new ProcessResult(0, text, ""));
        });
        await Assert.ThrowsAsync<InvalidDataException>(() => client.ListAsync("--repo bad", default));
        Assert.Empty(commands);
        var items = await client.ListAsync("a/b", default);
        Assert.True(items[0].IsDraft);
        var snapshot = await client.FetchAsync("a/b", items[0], default);
        Assert.Equal("alex", snapshot.Author);
        Assert.False(snapshot.IsPartial);
        Assert.Equal(["list", "view", "diff", "view"], commands.Select(x => x[1]));
        Assert.All(commands, args => Assert.Contains("github.com/a/b", args));
    }

    [Fact]
    public async Task RejectsBaseDriftDuringDownload()
    {
        var responses = new Queue<string>([View, Diff, View.Replace("123", "456")]);
        var client = new GhCliClient((_, _) => Task.FromResult(new ProcessResult(0, responses.Dequeue(), "")));
        await Assert.ThrowsAsync<InvalidDataException>(() => client.FetchAsync("a/b", Item, default));
        Assert.Empty(responses);
    }
}
