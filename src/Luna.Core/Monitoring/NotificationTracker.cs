using System.Security.Cryptography;
using System.Text;
using Luna.Core.Models;
using Luna.Core.Storage;

namespace Luna.Core.Monitoring;

public sealed record WatchIdentity(string Account, string RepositoryId);
public sealed record ReviewAlert(int Number, bool Updated);

public sealed class NotificationTracker(string? root = null)
{
    private sealed record History(Dictionary<int, HashSet<string>> Seen, Guid NewEpoch, Guid UpdateEpoch);

    public List<ReviewAlert> Observe(WatchIdentity identity, PullRequestItem[] items, Settings settings)
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"github.com/{identity.Account}/{identity.RepositoryId}")));
        var path = Path.Combine(root ?? JsonStore.Root, "monitor", key + ".json");
        var state = JsonStore.Read<History>(path);
        var seen = state?.Seen ?? [];
        var alerts = new List<ReviewAlert>();
        HashSet<int>? reviewed = null;
        foreach (var item in items)
        {
            if (!seen.TryGetValue(item.Number, out var heads))
            {
                seen.Add(item.Number, [item.HeadRefOid]);
                if (settings.NotifyNew && state?.NewEpoch == settings.NewEpoch)
                    alerts.Add(new(item.Number, false));
            }
            else if (heads.Add(item.HeadRefOid) && settings.NotifyUpdates && state?.UpdateEpoch == settings.UpdateEpoch)
            {
                reviewed ??= new SessionStore(root).ReviewedNumbers(new("github.com", identity.RepositoryId), identity.Account);
                if (reviewed.Contains(item.Number)) alerts.Add(new(item.Number, true));
            }
        }
        JsonStore.Write(path, new History(seen, settings.NewEpoch, settings.UpdateEpoch));
        return alerts;
    }
}
