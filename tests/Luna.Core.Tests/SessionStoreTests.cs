using System.Text.Json;
using Luna.Core.Models;
using Luna.Core.Storage;

namespace Luna.Core.Tests;

public sealed class SessionStoreTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory().FullName;
    public void Dispose() => Directory.Delete(root, true);

    [Fact]
    public void RevisionAccountAndModeAreIsolated()
    {
        var key = new SessionKey(new("github.com", "13"), "alex", 42, ReviewMode.Fast, new("abc", "main", "digest"));
        var store = new SessionStore(root);
        store.Save(new(key) { Draft = "first" });
        store.Save(new(key) { Draft = "edited", Conversations = [new(Provider.Codex, "model", "uuid")] });
        var restored = new SessionStore(root).Load(key)!;
        Assert.Equal("edited", restored.Draft);
        Assert.Equal("uuid", Assert.Single(restored.Conversations).ThreadId);
        var revision = key.Revision with { HeadRefOid = "def" };
        Assert.True(restored.IsStale(revision));
        Assert.Null(store.Load(key with { Revision = revision }));
        Assert.Null(store.Load(key with { Account = "other" }));
        Assert.Null(store.Load(key with { Number = 43 }));
        Assert.Null(store.Load(key with { Mode = ReviewMode.Deep }));
        Assert.Empty(Directory.GetFiles(root, "*.tmp", SearchOption.AllDirectories));
        store.Delete(key);
        Assert.Null(store.Load(key));
    }

    [Fact]
    public void SettingsSurviveRestartAndCorruptFilesArePreserved()
    {
        var store = new SettingsStore(root);
        store.Save(new() { SidebarWidth = 311, PromptOverrides = new() { ["Core/Verdict"] = "custom" } });
        var settings = new SettingsStore(root).Load();
        Assert.Equal(311, settings.SidebarWidth);
        Assert.Equal("custom", settings.PromptOverrides["Core/Verdict"]);
        var file = Path.Combine(root, "settings.json");
        File.WriteAllText(file, "{");
        Assert.Throws<JsonException>(() => store.Save(new()));
        Assert.Equal("{", File.ReadAllText(file));
    }
}
