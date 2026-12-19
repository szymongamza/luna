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
    public void CountsOnlyChangedLinesInTheCurrentFile()
    {
        using var vm = new MainWindowViewModel();
        Assert.Equal((1, 1), (vm.Additions, vm.Deletions));
        vm.CurrentFile = new DiffFile("next.cs", null,
            [new(1, 1, " context"), new(null, 2, "+added"), new(null, 3, "+more")], false, false);
        Assert.Equal((2, 0), (vm.Additions, vm.Deletions));
        vm.CurrentFile = null;
        Assert.Equal((0, 0), (vm.Additions, vm.Deletions));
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
