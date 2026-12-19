using Luna.Core.Models;
using Luna.Core.Monitoring;
using Luna.Core.Storage;

namespace Luna.Core.Tests;

public class NotificationTrackerTests
{
    [Fact]
    public void BaselinesAreAccountScopedAndRepeatedHeadsStaySilentAcrossRestarts()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var settings = new Settings();
            var who = new WatchIdentity("alex", "repo");
            var first = new PullRequestItem(1, "First", "abc", default);
            var second = first with { Number = 2 };
            List<ReviewAlert> Run(params PullRequestItem[] items) =>
                new NotificationTracker(root.FullName).Observe(who, items, settings);
            Assert.Empty(Run(first));
            Assert.Equal(new ReviewAlert(2, false), Assert.Single(Run(first, second)));
            Assert.Empty(Run(first, second with { HeadRefOid = "unreviewed" }));
            var session = new ReviewSession(new(new("github.com", "repo"), "alex", 1, ReviewMode.Fast,
                new("abc", "main", "digest"))) { Phase = ReviewPhase.Verdict };
            new SessionStore(root.FullName).Save(session);
            var pushed = first with { HeadRefOid = "next" };
            Assert.Equal(new ReviewAlert(1, true), Assert.Single(Run(pushed)));
            Assert.Empty(Run(first, second));
            settings = settings with { NotifyNew = false };
            Assert.Equal(new ReviewAlert(1, true), Assert.Single(Run(first with { Number = 3 }, first with { HeadRefOid = "another" })));
            settings = settings with { NotifyNew = true, NewEpoch = Guid.NewGuid(), NotifyUpdates = false };
            Assert.Empty(Run(first with { Number = 4 }, first with { HeadRefOid = "quiet" }));
            Assert.Equal(new ReviewAlert(5, false), Assert.Single(Run(first with { Number = 5 })));
            who = who with { Account = "other" };
            Assert.Empty(Run(first, second));
        }
        finally { root.Delete(true); }
    }
}
