using Luna.Core.Models;

namespace Luna.Core.Storage;

public sealed class SettingsStore(string? root = null)
{
    public string DataRoot { get; } = root ?? JsonStore.Root;
    private readonly string path = Path.Combine(root ?? JsonStore.Root, "settings.json");

    public Settings Load() => JsonStore.Read<Settings>(path) ?? new();
    public void Save(Settings settings) => JsonStore.Write(path, settings);
}
