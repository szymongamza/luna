using Luna.Core.Models;
using Luna.Desktop.ViewModels;

namespace Luna.Desktop.Tests;

public class LayoutTests
{
    [Fact]
    public void RestoresWidthsWithinWindowBounds()
    {
        var settings = new Settings { SidebarWidth = 340, ReviewWidth = 430 };
        Assert.Equal((340d, 430d), MainWindowViewModel.Fit(settings, 1200));
        var (left, right) = MainWindowViewModel.Fit(settings, 800);
        Assert.True(left >= 190 && right >= 260 && left + right <= 484);
    }

    [Fact]
    public void SelectingAnotherFixtureUpdatesReview()
    {
        using var vm = new MainWindowViewModel();
        var original = (vm.CurrentFile, vm.Description);
        vm.Selected = vm.Reviews[1];
        Assert.NotEqual(original.CurrentFile, vm.CurrentFile);
        Assert.NotEqual(original.Description, vm.Description);
    }
}
