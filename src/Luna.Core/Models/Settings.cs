namespace Luna.Core.Models;

public sealed record Settings
{
    public RepoConfig[] Repositories { get; init; } = [];
    public double SidebarWidth { get; init; } = 260;
    public double ReviewWidth { get; init; } = 350;
    public Guid NewEpoch { get; init; }
    public Guid UpdateEpoch { get; init; }
    public bool NotifyNew { get; init; } = true;
    public bool NotifyUpdates { get; init; } = true;
    public int RefreshMinutes { get; init; } = 5;
    public Provider Provider { get; init; }
    public Dictionary<string, string> PromptOverrides { get; init; } = [];
}
