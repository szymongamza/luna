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
        public int Calls { get; private set; }
        public Task<PullRequestItem[]> ListAsync(string repository, CancellationToken token)
        {
            Calls++;
            return Offline ? throw new IOException("Offline") : Task.FromResult<PullRequestItem[]>(
                [new(10, "First", "abc", default), new(11, "Second", "def", default)]);
        }

        public Task<PullRequestSnapshot> FetchAsync(string repository, PullRequestItem item, CancellationToken token) =>
            item.Number == 10 ? First.Task : Task.FromResult(Snapshot("def"));

        public static PullRequestSnapshot Snapshot(string sha) => new("demo", sha, new(sha, "main", "digest"),
            DiffParser.Parse("diff --git a/file b/file\n@@ -3 +3 @@\n-old\n+new"), 1);
    }

    [Fact]
    public async Task PollsSavedRepositoriesOnlyWhenDueAndAllowed()
    {
        var client = new FakeClient();
        var settings = new Settings
        {
            Repositories = [new("demo/first"), new("demo/second")],
            NotifyNew = false, NotifyUpdates = false
        };
        using var vm = new MainWindowViewModel(client, settings);
        var now = DateTimeOffset.UtcNow;
        await vm.PollAsync(false, now);
        Assert.Equal(0, client.Calls);
        await vm.PollAsync(true, now);
        await vm.PollAsync(true, now.AddMinutes(4));
        Assert.Equal(2, client.Calls);
        vm.NotifyUpdates = true;
        await vm.PollAsync(false, now.AddMinutes(5));
        Assert.Equal(4, client.Calls);
        Assert.NotEqual(settings.UpdateEpoch, vm.Preferences(settings).UpdateEpoch);
    }

    [Fact]
    public async Task FastReviewPinsStayWithinTheSelectedRevision()
    {
        using var vm = new MainWindowViewModel();
        await vm.FastCommand.ExecuteAsync(null);
        vm.SelectedLine = vm.CurrentFile!.Lines[2];
        vm.SavePinCommand.Execute(null);
        vm.SavePinCommand.Execute(null);
        Assert.Single(vm.Review!.Pins);
        Assert.Equal(ReviewMode.Fast, vm.Review.Key.Mode);
        vm.Selected = vm.Reviews[1];
        Assert.Null(vm.Review);
        Assert.False(vm.CanDeep);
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
