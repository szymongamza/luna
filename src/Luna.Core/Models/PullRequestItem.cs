namespace Luna.Core.Models;

public sealed record RepoConfig(string Name, string? ClonePath = null);

public sealed record PullRequestItem(int Number, string Title, string HeadRefOid,
    DateTimeOffset UpdatedAt, bool IsDraft = false)
{
    public string Label => IsDraft ? $"#{Number} · Draft" : $"#{Number}";
}

public sealed record PullRequestSnapshot(string Author, string Body, Revision Revision,
    DiffFile[] Files, int ChangedFiles)
{
    public bool IsPartial => Files.Length != ChangedFiles || Files.Any(file => file.Incomplete);
}
