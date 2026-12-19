using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Luna.Core.Storage;
using Luna.Desktop.Views;

[assembly: AvaloniaTestApplication(typeof(Luna.Desktop.Tests.TestAppBuilder))]

namespace Luna.Desktop.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

public class ShellTests
{
    [AvaloniaFact]
    public void PinsBothSidesAndClearsPinOnNavigation()
    {
        var root = Directory.CreateTempSubdirectory();
        var window = new MainWindow(new SettingsStore(root.FullName));
        try
        {
            window.Show();
            var requests = window.FindControl<ListBox>("PullRequests")!;
            var lines = window.FindControl<ListBox>("DiffLines")!;
            var pin = window.FindControl<TextBlock>("LinePin")!;
            lines.SelectedIndex = 1;
            Assert.Equal("src/Client.cs · old line 12", pin.Text);
            lines.SelectedIndex = 2;
            Assert.Equal("src/Client.cs · new line 12", pin.Text);
            requests.SelectedIndex = 1;
            Assert.True(string.IsNullOrEmpty(pin.Text));
            lines.SelectedIndex = 1;
            Assert.Equal("src/History.cs · old line 12", pin.Text);
        }
        finally
        {
            window.Close();
            root.Delete(true);
        }
    }

    [AvaloniaFact]
    public void ReopensWithSavedPaneWidths()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var store = new SettingsStore(root.FullName);
            var first = new MainWindow(store);
            first.Show();
            var columns = first.FindControl<Grid>("Workspace")!.ColumnDefinitions;
            columns[0].Width = new GridLength(225);
            columns[4].Width = new GridLength(310);
            first.UpdateLayout();
            first.Close();

            var second = new MainWindow(new SettingsStore(root.FullName));
            second.Show();
            second.UpdateLayout();
            var restored = second.FindControl<Grid>("Workspace")!.ColumnDefinitions;
            Assert.Equal(225d, restored[0].ActualWidth, 1);
            Assert.Equal(310d, restored[4].ActualWidth, 1);
            second.Close();
        }
        finally { root.Delete(true); }
    }
}
