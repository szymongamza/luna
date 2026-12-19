namespace Luna.Desktop.Theme;

public sealed class OmarchyThemeAdapter(string? currentDirectory = null) : IThemeAdapter
{
    private readonly string current = currentDirectory ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local/state/omarchy/current");
    private FileSystemWatcher? watcher;
    private Timer? timer;
    private readonly Lock gate = new();
    private Palette? previous;
    private bool initialized;
    private bool disposed;

    public void Start(Action<Palette?> apply)
    {
        void Read()
        {
            lock (gate)
            {
                if (disposed) return;
                Palette? next = null;
                try
                {
                    next = ThemeParser.Parse(File.ReadAllText(Path.Combine(current, "theme", "colors.toml")));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                if (initialized && next == previous) return;
                previous = next;
                initialized = true;
                apply(next);
            }
        }

        Read();
        // Reopen the path periodically as well, since symlink targets can change outside the watched tree.
        timer = new Timer(_ => Read(), null, 2000, 2000);
        if (!Directory.Exists(current)) return;
        try
        {
            watcher = new FileSystemWatcher(current) { IncludeSubdirectories = true };
            watcher.Changed += Schedule;
            watcher.Created += Schedule;
            watcher.Deleted += Schedule;
            watcher.Renamed += Schedule;
            watcher.EnableRaisingEvents = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private void Schedule(object sender, FileSystemEventArgs args)
    {
        lock (gate)
            if (!disposed) timer?.Change(150, 2000);
    }

    public void Dispose()
    {
        lock (gate) disposed = true;
        timer?.Dispose();
        watcher?.Dispose();
    }
}
