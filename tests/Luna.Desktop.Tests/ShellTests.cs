using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Luna.Core.Storage;
using Luna.Core.Models;
using Luna.Desktop.ViewModels;
using Avalonia.Controls.Primitives;
using AvaloniaEdit;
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
    public void RepositoryAndNotificationControlsUpdatePreferences()
    {
        var root = Directory.CreateTempSubdirectory();
        var window = new MainWindow(new SettingsStore(root.FullName));
        try
        {
            window.Show();
            var vm = (MainWindowViewModel)window.DataContext!;
            window.FindControl<AtomUI.Controls.LineEdit>("RepositoryInput")!.Text = "owner/project";
            Assert.Equal("owner/project", vm.Repository);
            vm.SettingsOpen = true;
            window.UpdateLayout();
            var toggle = window.FindControl<AtomUI.Controls.ToggleSwitch>("NewAlerts")!;
            var previous = vm.NotifyNew;
            var updates = vm.NotifyUpdates;
            toggle.SetCurrentValue(AtomUI.Controls.ToggleSwitch.IsCheckedProperty, !previous);
            Assert.Equal(!previous, vm.NotifyNew);
            Assert.Equal(updates, vm.NotifyUpdates);
        }
        finally
        {
            window.Close();
            root.Delete(true);
        }
    }

    [AvaloniaFact]
    public void LargeDiffVirtualizesRowsAndSupportsTextSelection()
    {
        var root = Directory.CreateTempSubdirectory();
        var window = new MainWindow(new SettingsStore(root.FullName));
        try
        {
            window.Show();
            var vm = (MainWindowViewModel)window.DataContext!;
            var view = window.FindControl<DiffView>("Changes")!;
            var list = view.FindControl<ListBox>("DiffLines")!;
            var file = new DiffFile("src/Large.cs", null, Enumerable.Range(1, 20000)
                .Select(i => new DiffLine(null, i, $"+line {i}")).ToArray(), false, false);
            vm.Files = [file];
            vm.CurrentFile = file;
            window.UpdateLayout();
            list.ScrollIntoView(19999);
            window.UpdateLayout();
            Assert.InRange(list.GetRealizedContainers().Count(), 1, 200);
            list.SelectedIndex = 19999;
            Assert.Equal("src/Large.cs · new line 20000", vm.Anchor);
            var toggle = view.FindControl<ToggleButton>("Raw")!;
            toggle.IsChecked = true;
            toggle.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();
            var editor = view.FindControl<TextEditor>("Editor")!;
            Assert.True(editor.IsReadOnly);
            Assert.Equal(20000, editor.Document.LineCount);
            editor.Select(0, 7);
            Assert.Equal("+line 1", editor.SelectedText);
            editor.TextArea.Caret.Line = 15000;
            Assert.Equal("src/Large.cs · new line 15000", vm.Anchor);
        }
        finally
        {
            window.Close();
            root.Delete(true);
        }
    }

    [AvaloniaFact]
    public void PinsBothSidesAndClearsPinOnNavigation()
    {
        var root = Directory.CreateTempSubdirectory();
        var window = new MainWindow(new SettingsStore(root.FullName));
        try
        {
            window.Show();
            var requests = window.FindControl<ListBox>("PullRequests")!;
            var lines = window.FindControl<DiffView>("Changes")!.FindControl<ListBox>("DiffLines")!;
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
