using AtomUI.Controls;
using AtomUI.Theme;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia;
using Luna.Desktop.Theme;
using Luna.Desktop.Views;

namespace Luna.Desktop;

public partial class App : Application
{
    private Palette? custom;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        this.UseAtomUI(builder => builder.UseOSSControls());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (PlatformSettings is { } platform)
            platform.ColorValuesChanged += (_, _) => UpdateBrushes();
        UpdateBrushes();
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            IThemeAdapter adapter = OperatingSystem.IsLinux()
                ? new OmarchyThemeAdapter() : new DefaultThemeAdapter();
            adapter.Start(palette => Dispatcher.UIThread.Post(() =>
            {
                custom = palette;
                UpdateBrushes();
            }));
            desktop.Exit += (_, _) => adapter.Dispose();
            desktop.MainWindow = new MainWindow();
        }
        base.OnFrameworkInitializationCompleted();
    }

    private void UpdateBrushes()
    {
        // AtomUI owns RequestedThemeVariant and uses named variants for dark mode.
        var dark = custom?.Dark ?? (PlatformSettings?.GetColorValues().ThemeVariant == PlatformThemeVariant.Dark);
        Styles.OfType<IThemeManager>().Single().IsDarkThemeMode = dark;
        // Give Fluent controls and AvaloniaEdit a platform variant beneath the AtomUI resources.
        Resources["WorkspaceTheme"] = new ThemeVariant(ActualThemeVariant.Key,
            dark ? ThemeVariant.Dark : ThemeVariant.Light);
        var colors = custom ?? (dark
            ? new Palette(true, "#14171e", "#1b202b", "#e0e6f0", "#79b6ff", "#203857", "#353c49", "#87dbb2", "#fa979d")
            : new Palette(false, "#ffffff", "#f5f6fa", "#202634", "#135ec2", "#e3efff", "#dce0ea", "#14643e", "#ac2839"));
        void Set(string key, string hex) => Resources[key] = new SolidColorBrush(Color.Parse(hex));
        Set("CanvasBrush", colors.Background);
        Set("PanelBrush", colors.Surface);
        Set("InkBrush", colors.Foreground);
        Set("AccentInk", colors.Accent);
        Set("DividerBrush", colors.Border);
        Set("SelectedBrush", colors.Selection);
        Resources["AddBackground"] = new SolidColorBrush(Color.Parse(colors.Added), 0.11);
        Resources["DeleteBackground"] = new SolidColorBrush(Color.Parse(colors.Removed), 0.11);
        Set("AddInk", colors.Added);
        Set("DeleteInk", colors.Removed);
    }
}
