using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Luna.Core.Models;
using Luna.Core.Storage;
using Luna.Desktop.ViewModels;

namespace Luna.Desktop.Views;

public partial class MainWindow : Window
{
    private readonly SettingsStore store;
    private Settings settings = new();
    private bool ready;

    public MainWindow() : this(new SettingsStore()) { }

    public MainWindow(SettingsStore store)
    {
        InitializeComponent();
        this.store = store;

        try { settings = store.Load(); }
        catch (Exception ex) when (IsStorageError(ex))
        {
            Title = "Luna · Settings unreadable · Using defaults";
        }

        var model = new MainWindowViewModel(new Luna.Core.GitHub.GhCliClient(), settings, store.DataRoot);
        DataContext = model;
        var timer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        timer.Tick += async (_, _) => await model.PollAsync(IsActive, DateTimeOffset.UtcNow);
        Activated += async (_, _) =>
        {
            if (ready) await model.PollAsync(true, DateTimeOffset.UtcNow);
        };
        Closed += (_, _) =>
        {
            timer.Stop();
            model.Dispose();
        };
        Opened += (_, _) =>
        {
            Fit(settings);
            ready = true;
            timer.Start();
        };
        SizeChanged += (_, _) =>
        {
            if (ready) Fit(Current());
        };
        Closing += (_, _) =>
        {
            if (!ready) return;
            try { store.Save(model.Preferences(Current())); }
            catch (Exception ex) when (IsStorageError(ex))
            {
                Console.Error.WriteLine("Unable to save Luna settings. Existing data was preserved.");
            }
        };
    }

    private static bool IsStorageError(Exception ex) =>
        ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException;

    private Settings Current() => settings with
    {
        SidebarWidth = Workspace.ColumnDefinitions[0].ActualWidth,
        ReviewWidth = Workspace.ColumnDefinitions[4].ActualWidth
    };

    private void Fit(Settings value)
    {
        var (left, right) = MainWindowViewModel.Fit(value, ClientSize.Width);
        Workspace.ColumnDefinitions[0].Width = new GridLength(left);
        Workspace.ColumnDefinitions[4].Width = new GridLength(right);
    }
}
