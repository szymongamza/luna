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

        var model = new MainWindowViewModel(new Luna.Core.GitHub.GhCliClient(), settings);
        DataContext = model;
        Closed += (_, _) => model.Dispose();
        Opened += (_, _) =>
        {
            Fit(settings);
            ready = true;
        };
        SizeChanged += (_, _) =>
        {
            if (ready) Fit(Current());
        };
        Closing += (_, _) =>
        {
            if (!ready) return;
            try { store.Save(Current() with { Repositories = model.Repositories }); }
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
