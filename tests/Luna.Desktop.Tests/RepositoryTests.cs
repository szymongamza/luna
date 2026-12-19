using Luna.Core.GitHub;
using Luna.Core.Models;
using Luna.Core.Review;
using Luna.Desktop.ViewModels;

namespace Luna.Desktop.Tests;

public class RepositoryTests
{
    private sealed class FakeClient : IGitHubClient
    {
        public TaskCompletionSource<PullRequestSnapshot> First { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Offline { get; set; }
        public Task<PullRequestItem[]> ListAsync(string repository, CancellationToken token) =>
            Offline ? throw new IOException("Offline") : Task.FromResult<PullRequestItem[]>(
                [new(10, "First", "abc", default), new(11, "Second", "def", default)]);

        public Task<PullRequestSnapshot> FetchAsync(string repository, PullRequestItem item, CancellationToken token) =>
            item.Number == 10 ? First.Task : Task.FromResult(Snapshot("def"));

        public static PullRequestSnapshot Snapshot(string sha) => new("demo", sha, new(sha, "main", "digest"),
            DiffParser.Parse("diff --git a/file b/file\n@@ -3 +3 @@\n-old\n+new"), 1);
    }

    [Fact]
    public async Task IgnoresStaleLoadsAndKeepsLastResultsOnFailure()
    {
        var client = new FakeClient();
        using var vm = new MainWindowViewModel(client, new()) { Repository = "luna/demo", ClonePath = "/repo" };
        var first = vm.RefreshAsync(default);
        vm.Selected = vm.Reviews[1];
        await vm.SelectionLoaded;
        client.First.SetResult(FakeClient.Snapshot("abc"));
        await first;
        Assert.Equal("def", vm.Description);
        Assert.Equal("/repo", Assert.Single(vm.Repositories).ClonePath);
        vm.SelectedLine = vm.CurrentFile!.Lines[1];
        Assert.Equal("file · old line 3", vm.Anchor);
        await vm.RefreshAsync(default);
        Assert.Equal(11, vm.Selected!.Number);
        client.Offline = true;
        await vm.RefreshAsync(default);
        Assert.Equal("Offline", vm.Message);
        Assert.Equal("def", vm.Description);
        vm.ShowSamplesCommand.Execute(null);
        Assert.Empty(vm.Anchor);
        Assert.Equal(3, vm.Reviews.Length);
    }
}
