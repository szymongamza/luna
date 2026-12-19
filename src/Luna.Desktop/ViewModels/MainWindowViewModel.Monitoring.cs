using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Luna.Core.GitHub;
using Luna.Core.Models;
using Luna.Core.Monitoring;

namespace Luna.Desktop.ViewModels;

public partial class MainWindowViewModel
{
    private readonly SemaphoreSlim refreshGate = new(1, 1);
    private readonly NotificationTracker tracker;
    private DateTimeOffset lastPoll = DateTimeOffset.MinValue;
    private DateTimeOffset retryAfter;
    private Guid newEpoch, updateEpoch;
    [ObservableProperty] private bool notifyNew;
    [ObservableProperty] private bool notifyUpdates;
    [ObservableProperty] private int refreshMinutes;
    [ObservableProperty] private string[] available = [];
    [ObservableProperty] private string? discovered;
    [ObservableProperty] private string monitorStatus = "";
    [ObservableProperty] private bool settingsOpen;

    public Settings Preferences(Settings settings) => settings with
    {
        Repositories = Repositories,
        NewEpoch = newEpoch,
        UpdateEpoch = updateEpoch,
        NotifyNew = NotifyNew,
        NotifyUpdates = NotifyUpdates,
        RefreshMinutes = Math.Clamp(RefreshMinutes, 1, 120)
    };

    partial void OnNotifyNewChanged(bool value) => newEpoch = Guid.NewGuid();
    partial void OnNotifyUpdatesChanged(bool value) => updateEpoch = Guid.NewGuid();
    partial void OnDiscoveredChanged(string? value)
    {
        if (value == null) return;
        UseRepository(Repositories.FirstOrDefault(r => r.Name == value) ?? new(value));
    }

    [RelayCommand]
    private async Task DiscoverAsync()
    {
        if (client is not IRepositoryDirectory directory) return;
        try
        {
            Available = await directory.DiscoverAsync(lifetime.Token);
            MonitorStatus = Available.Length == 0 ? "No owned repositories found." : "Choose a repository below.";
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception ex) when (IsRequestError(ex)) { MonitorStatus = ErrorText(ex); }
    }

    [RelayCommand]
    private void Forget()
    {
        Repositories = Repositories.Where(r => !r.Name.Equals(Repository.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
        if (CurrentRepository.Equals(Repository.Trim(), StringComparison.OrdinalIgnoreCase)) ShowSamples();
    }

    public async Task PollAsync(bool windowActive, DateTimeOffset now)
    {
        if (Repositories.Length == 0 || (!windowActive && !NotifyNew && !NotifyUpdates) ||
            now < retryAfter || now - lastPoll < TimeSpan.FromMinutes(Math.Clamp(RefreshMinutes, 1, 120)) ||
            !refreshGate.Wait(0)) return;
        lastPoll = now;
        var token = lifetime.Token;
        try
        {
            foreach (var repo in Repositories)
            {
                if (token.IsCancellationRequested || now < retryAfter) return;
                try
                {
                    var items = await client.ListAsync(repo.Name, token);
                    if (!Repositories.Contains(repo) || token.IsCancellationRequested) continue;
                    if (repo.Name == active && !Reviews.SequenceEqual(items))
                    {
                        var selected = Selected;
                        if (selected != null && items.Contains(selected) && snapshot != null)
                        {
                            replacing = true;
                            Reviews = items;
                            Selected = items.First(i => i.Number == selected.Number);
                            replacing = false;
                        }
                        else
                        {
                            Replace(items, selected?.Number);
                            await SelectionLoaded;
                        }
                    }
                    if (repo.Name == active) Status = $"Updated {now.LocalDateTime:t}";
                    await ObserveAsync(repo.Name, items, token);
                }
                catch (Exception ex) when (IsRequestError(ex))
                {
                    if (repo.Name == active) Status = "Stale · Refresh failed";
                    MonitorStatus = $"{repo.Name} · {ErrorText(ex)}";
                    if (ex is RateLimitException)
                    {
                        retryAfter = now.AddHours(1);
                        break;
                    }
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally { refreshGate.Release(); }
    }

    private async Task ObserveAsync(string name, PullRequestItem[] items, CancellationToken token)
    {
        if (client is not IRepositoryDirectory directory || (!NotifyNew && !NotifyUpdates)) return;
        try
        {
            var identity = await directory.IdentifyAsync(name, token);
            var preferences = Preferences(new());
            var alerts = await Task.Run(() => tracker.Observe(identity, items, preferences), token);
            token.ThrowIfCancellationRequested();
            alerts.RemoveAll(a => a.Updated ? !NotifyUpdates : !NotifyNew);
            await NativeNotifications.SendAsync(name, alerts, token);
        }
        catch (Exception ex) when (IsRequestError(ex) || ex is Win32Exception)
        {
            if (ex is RateLimitException) retryAfter = DateTimeOffset.UtcNow.AddHours(1);
            MonitorStatus = $"Alerts unavailable for {name} · {ErrorText(ex)}";
        }
    }
}
