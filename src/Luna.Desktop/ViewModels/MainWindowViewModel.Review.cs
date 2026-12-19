using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Luna.Core.Git;
using Luna.Core.Models;
using Luna.Core.Storage;
using Luna.Core.GitHub;

namespace Luna.Desktop.ViewModels;

public partial class MainWindowViewModel
{
    private readonly GitWorktreeManager worktrees;
    private PullRequestSnapshot? snapshot;
    private readonly SessionStore sessions;
    [ObservableProperty] private ReviewSession? review;
    [ObservableProperty] private ManagedTree[] managed = [];
    [ObservableProperty] private ManagedTree? cleanupTarget;
    [ObservableProperty] private string reviewStatus = "";
    [ObservableProperty] private bool canReview;
    [ObservableProperty] private bool canDeep;
    [ObservableProperty] private bool working;
    [ObservableProperty] private string treePath = "";

    partial void OnCleanupTargetChanged(ManagedTree? value) =>
        TreePath = value == null ? "" : worktrees.DirectoryFor(value);

    private void ReloadTrees()
    {
        try
        {
            Managed = worktrees.List();
            CleanupTarget = Managed.FirstOrDefault();
        }
        catch (Exception ex) when (IsRequestError(ex)) { ReviewStatus = ErrorText(ex); }
    }

    [RelayCommand]
    private Task FastAsync() => BeginAsync(ReviewMode.Fast);

    [RelayCommand]
    private Task DeepAsync() => BeginAsync(ReviewMode.Deep);

    private async Task BeginAsync(ReviewMode mode)
    {
        if (Working || !CanReview || snapshot == null || Selected == null) return;
        var current = snapshot;
        var number = Selected.Number;
        var config = Repositories.FirstOrDefault(r => r.Name == active);
        if (mode == ReviewMode.Deep && (!CanDeep || config?.ClonePath == null)) return;
        Working = true;
        Review = null;
        ReviewStatus = "Preparing review…";
        try
        {
            var identity = config != null && client is IRepositoryDirectory directory
                ? await directory.IdentifyAsync(config.Name, lifetime.Token) : null;
            if (!ReferenceEquals(snapshot, current)) return;
            var key = new SessionKey(new("github.com", identity?.RepositoryId ?? "sample"),
                identity?.Account ?? "offline", number, mode, current.Revision);
            ManagedTree? tree = null;
            if (mode == ReviewMode.Deep)
            {
                ReviewStatus = "Verifying PR head…";
                tree = await worktrees.PrepareAsync(config!, number, current.Revision.HeadRefOid, lifetime.Token);
                if (!ReferenceEquals(snapshot, current)) return;
            }
            var session = identity == null ? new ReviewSession(key) : sessions.Load(key) ?? new(key);
            if (identity != null) sessions.Save(session);
            Review = session;
            ReviewStatus = tree == null ? "Fast Review · Diff only" : $"Deep Review · {worktrees.DirectoryFor(tree)}";
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception ex) when (IsRequestError(ex))
        {
            if (ReferenceEquals(snapshot, current))
                ReviewStatus = ErrorText(ex) + (mode == ReviewMode.Deep ? " Try Fast Review." : "");
        }
        finally { Working = false; ReloadTrees(); }
    }

    [RelayCommand]
    private void SavePin()
    {
        if (Review == null || CurrentFile == null || SelectedLine?.Anchor(CurrentFile.Path) is not { } pin) return;
        var next = Review with { Pins = Review.Pins.Append(pin).Distinct().ToArray() };
        try
        {
            if (active != null && client is IRepositoryDirectory) sessions.Save(next);
            Review = next;
        }
        catch (Exception ex) when (IsRequestError(ex)) { ReviewStatus = ErrorText(ex); }
    }

    [RelayCommand]
    private async Task CleanupAsync()
    {
        if (Working || CleanupTarget == null) return;
        Working = true;
        var target = CleanupTarget;
        try
        {
            await worktrees.RemoveAsync(target, lifetime.Token);
            if (Review?.Key.Mode == ReviewMode.Deep && active == target.Repository && Review.Key.Number == target.Number &&
                Review.Key.Revision.HeadRefOid == target.Head) Review = null;
            ReviewStatus = $"Removed {target.Label}.";
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception ex) when (IsRequestError(ex)) { ReviewStatus = ErrorText(ex); }
        finally { Working = false; ReloadTrees(); }
    }
}
