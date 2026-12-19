using Luna.Core.Models;
using Luna.Core.Review;

namespace Luna.Core.Tests;

public class PromptRegistryTests
{
    [Fact]
    public void AppliesEachLanguageOnceAndScopesOverrides()
    {
        var registry = new PromptRegistry();
        var repo = new Repository("github.com", "12");
        var settings = new Settings();
        string[] paths = ["a.cs", "b.ts", "c.tsx", "d.py", "docs.md"];
        foreach (var phase in Enum.GetValues<ReviewPhase>())
            Assert.Equal(5, registry.Compose(phase, paths, repo, settings).Layers.Length);
        var original = registry.Compose(ReviewPhase.Verdict, paths, repo, settings);
        settings.PromptOverrides[PromptRegistry.RepositoryKey(repo)] = "Private rules";
        settings.PromptOverrides["Core/Verdict"] = "Custom verdict";
        var edited = registry.Compose(ReviewPhase.Verdict, paths, repo, settings);
        Assert.StartsWith("Custom verdict", edited.Text);
        Assert.EndsWith("Private rules", edited.Text);
        Assert.DoesNotContain("Private rules", registry.Compose(ReviewPhase.Verdict, [], repo with { Id = "123" }, settings).Text);
        settings.PromptOverrides.Clear();
        Assert.Equal(original.Version, registry.Compose(ReviewPhase.Verdict, paths.Reverse(), repo, settings).Version);
    }
}
