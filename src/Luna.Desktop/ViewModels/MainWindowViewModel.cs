using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Luna.Core.GitHub;
using Luna.Core.Models;
using Luna.Core.Review;

namespace Luna.Desktop.ViewModels;

public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly IGitHubClient client;
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? loading;
    private string? active;
    private bool replacing;

    [ObservableProperty] private string repository = "";
    [ObservableProperty] private string clonePath = "";
    [ObservableProperty] private RepoConfig[] repositories = [];
    [ObservableProperty] private string status = "Sample data · Offline";
    [ObservableProperty] private string currentRepository = "luna / demo";
    [ObservableProperty] private string message = "";
    [ObservableProperty] private PullRequestItem[] reviews = [];
    [ObservableProperty] private PullRequestItem? selected;
    [ObservableProperty] private DiffFile[] files = [];
    [ObservableProperty] private FileNode[] tree = [];
    partial void OnFilesChanged(DiffFile[] value) => Tree = FileNode.Build(value);
    [ObservableProperty] private DiffFile? currentFile;
    [ObservableProperty] private DiffLine? selectedLine;
    [ObservableProperty] private string anchor = "";
    [ObservableProperty] private string description = "";
    [ObservableProperty] private string revision = "";

    public Task SelectionLoaded { get; private set; } = Task.CompletedTask;

    public MainWindowViewModel() : this(new GhCliClient(), new()) { }

    public MainWindowViewModel(IGitHubClient client, Settings settings, string? dataRoot = null)
    {
        this.client = client;
        tracker = new(dataRoot);
        sessions = new(dataRoot);
        worktrees = new(dataRoot);
        NotifyNew = settings.NotifyNew;
        NotifyUpdates = settings.NotifyUpdates;
        RefreshMinutes = settings.RefreshMinutes;
        newEpoch = settings.NewEpoch;
        updateEpoch = settings.UpdateEpoch;
        ReloadTrees();
        Repositories = settings.Repositories;
        ShowSamples();
        if (Repositories.FirstOrDefault() is { } saved) UseRepository(saved);
    }

    [ObservableProperty] private RepoConfig? savedRepository;

    partial void OnSavedRepositoryChanged(RepoConfig? value)
    {
        if (value != null) UseRepository(value);
    }

    private void UseRepository(RepoConfig config)
    {
        Repository = config.Name;
        ClonePath = config.ClonePath ?? "";
    }

    [RelayCommand]
    private void ShowSamples()
    {
        RefreshCommand.Cancel();
        active = null;
        CurrentRepository = "luna / demo";
        Status = Repositories.Length == 0 ? "Sample data · Offline" : "Samples · Monitoring saved repos";
        SavedRepository = null;
        Repository = ClonePath = "";
        Replace([
            new(184, "Respect retry limits", "sample184", default),
            new(181, "Keep the original author", "sample181", default),
            new(176, "Skip empty batches", "sample176", default, true)
        ], null);
    }

    [RelayCommand]
    public async Task RefreshAsync(CancellationToken cancellation)
    {
        using var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, cancellation);
        var name = Repository.Trim();
        var clone = ClonePath.Trim();
        if (DateTimeOffset.UtcNow < retryAfter)
        {
            Status = "GitHub rate limit · Paused";
            return;
        }
        try { await refreshGate.WaitAsync(request.Token); }
        catch (OperationCanceledException) { return; }
        Status = "Refreshing…";
        try
        {
            var items = await client.ListAsync(name, request.Token);
            if (request.IsCancellationRequested) return;
            var keep = string.Equals(name, active, StringComparison.OrdinalIgnoreCase) ? Selected?.Number : null;
            active = CurrentRepository = name;
            Repositories = [new(name, clone.Length == 0 ? null : clone),
                .. Repositories.Where(r => !r.Name.Equals(name, StringComparison.OrdinalIgnoreCase))];
            Status = $"Updated {DateTime.Now:t}";
            Replace(items, keep);
            await SelectionLoaded;
            await ObserveAsync(name, items, request.Token);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) when (IsRequestError(ex))
        {
            if (ex is RateLimitException) retryAfter = DateTimeOffset.UtcNow.AddHours(1);
            Status = "Refresh failed · Previous results";
            Message = ErrorText(ex);
        }
        finally { refreshGate.Release(); }
    }

    private void Replace(PullRequestItem[] items, int? keep)
    {
        replacing = true;
        Selected = null;
        Reviews = items;
        Selected = items.FirstOrDefault(i => i.Number == keep) ?? items.FirstOrDefault();
        replacing = false;
        SelectionLoaded = LoadAsync(Selected);
    }

    partial void OnSelectedChanged(PullRequestItem? value)
    {
        if (!replacing) SelectionLoaded = LoadAsync(value);
    }

    [ObservableProperty] private int additions;
    [ObservableProperty] private int deletions;

    partial void OnCurrentFileChanged(DiffFile? value)
    {
        Additions = value?.Lines.Count(line => line.Added) ?? 0;
        Deletions = value?.Lines.Count(line => line.Removed) ?? 0;
        SelectedLine = null;
        Anchor = "";
    }

    partial void OnSelectedLineChanged(DiffLine? value)
    {
        Anchor = CurrentFile != null && value?.Anchor(CurrentFile.Path) is { } pin
            ? $"{pin.Path} · {(pin.IsLeft ? "old" : "new")} line {pin.Line}" : "";
    }

    private async Task LoadAsync(PullRequestItem? item)
    {
        loading?.Cancel();
        snapshot = null;
        Review = null;
        CanReview = CanDeep = false;
        ReviewStatus = "";
        CurrentFile = null;
        Files = [];
        Description = Revision = "";
        if (item == null)
        {
            Message = Reviews.Length == 0 ? "No open pull requests." : "Select a pull request.";
            return;
        }
        using var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        loading = request;
        Message = "Loading changes…";
        try
        {
            var snapshot = active == null ? Sample(item) : await client.FetchAsync(active, item, request.Token);
            if (request.IsCancellationRequested) return;
            this.snapshot = snapshot;
            CanReview = !snapshot.IsPartial && snapshot.Files.Length > 0;
            CanDeep = CanReview && Repositories.Any(r => r.Name == active && r.ClonePath != null);
            Revision = $"@{snapshot.Author}  ·  {item.HeadRefOid[..Math.Min(8, item.HeadRefOid.Length)]} → {snapshot.Revision.BaseBranch}";
            Description = string.IsNullOrWhiteSpace(snapshot.Body) ? "No description provided." : snapshot.Body;
            Files = snapshot.Files;
            CurrentFile = Files.FirstOrDefault();
            Message = snapshot.IsPartial ? "Incomplete diff. Some changes are missing." :
                Files.Length == 0 ? "No changed files." : "";
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) when (IsRequestError(ex))
        {
            if (ex is RateLimitException) retryAfter = DateTimeOffset.UtcNow.AddHours(1);
            if (!request.IsCancellationRequested) Message = ErrorText(ex);
        }
        finally
        {
            if (loading == request) loading = null;
        }
    }

    private static bool IsRequestError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or InvalidDataException or TimeoutException or System.Text.Json.JsonException;

    private static string ErrorText(Exception ex) => ex is System.Text.Json.JsonException
        ? "Unexpected GitHub response." : ex.Message;

    private static PullRequestSnapshot Sample(PullRequestItem item)
    {
        var (file, before, after, body) = item.Number switch
        {
            184 => ("Client", "if (attempt <= limit)", "if (attempt < limit)", "Does the limit include the first attempt?"),
            181 => ("History", "return editor.Name;", "return commit.Author;", "How should missing author metadata be displayed?"),
            _ => ("Queue", "await Send(batch);", "if (batch.Count > 0) await Send(batch);", "Does sending an empty batch have side effects?")
        };
        var path = $"src/{file}.cs";
        return new("demo", body, new(item.HeadRefOid, "main", "sample"),
            DiffParser.Parse($"diff --git a/{path} b/{path}\n@@ -12 +12 @@\n-{before}\n+{after}"), 1);
    }

    public void Dispose()
    {
        lifetime.Cancel();
        lifetime.Dispose();
    }

    public static (double Left, double Right) Fit(Settings settings, double width)
    {
        var available = Math.Max(450, width - 316);
        var left = Math.Clamp(settings.SidebarWidth, 190, available - 260);
        return (left, Math.Clamp(settings.ReviewWidth, 260, available - left));
    }
}
