using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Luna.Desktop.Theme;
using Luna.Desktop.Views;

namespace Luna.Desktop;

public partial class App : Application
{
    private Palette? custom;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        ActualThemeVariantChanged += (_, _) => UpdateBrushes();
        UpdateBrushes();
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            IThemeAdapter adapter = OperatingSystem.IsLinux()
                ? new OmarchyThemeAdapter() : new DefaultThemeAdapter();
            adapter.Start(palette => Dispatcher.UIThread.Post(() =>
            {
                custom = palette;
                RequestedThemeVariant = palette == null ? ThemeVariant.Default :
                    palette.Dark ? ThemeVariant.Dark : ThemeVariant.Light;
                UpdateBrushes();
            }));
            desktop.Exit += (_, _) => adapter.Dispose();
            desktop.MainWindow = new MainWindow();
        }
        base.OnFrameworkInitializationCompleted();
    }

    private void UpdateBrushes()
    {
        var colors = custom ?? (ActualThemeVariant == ThemeVariant.Dark
            ? new Palette(true, "#14171e", "#1b202b", "#e0e6f0", "#a9acff", "#303650", "#353c49", "#87dbb2", "#fa979d")
            : new Palette(false, "#ffffff", "#f5f6fa", "#202634", "#5142b3", "#e6e5fa", "#dce0ea", "#14643e", "#ac2839"));
        void Set(string key, string hex) => Resources[key] = new SolidColorBrush(Color.Parse(hex));
        Set("CanvasBrush", colors.Background);
        Set("PanelBrush", colors.Surface);
        Set("InkBrush", colors.Foreground);
        Set("AccentInk", colors.Accent);
        Set("DividerBrush", colors.Border);
        Set("SelectedBrush", colors.Selection);
        Set("AddInk", colors.Added);
        Set("DeleteInk", colors.Removed);
    }
}
