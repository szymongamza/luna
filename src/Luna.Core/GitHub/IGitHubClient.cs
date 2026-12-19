using Luna.Core.Models;

namespace Luna.Core.GitHub;

public interface IGitHubClient
{
    Task<PullRequestItem[]> ListAsync(string repository, CancellationToken token);
    Task<PullRequestSnapshot> FetchAsync(string repository, PullRequestItem item, CancellationToken token);
}

public interface IRepositoryDirectory
{
    Task<string[]> DiscoverAsync(CancellationToken token);
    Task<Monitoring.WatchIdentity> IdentifyAsync(string repository, CancellationToken token);
}
