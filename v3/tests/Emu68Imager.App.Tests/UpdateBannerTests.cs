// The "newer version available" banner.
using Avalonia.Headless.XUnit;
using Emu68Imager.App.ViewModels;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.Tests;

public sealed class UpdateBannerTests
{
    [AvaloniaFact]
    public void The_banner_is_hidden_until_there_is_a_newer_release()
    {
        var vm = new MainViewModel(TestDisks.List);
        Assert.False(vm.UpdateAvailable);

        vm.ShowUpdate(null);
        Assert.False(vm.UpdateAvailable);

        vm.ShowUpdate(new UpdateInfo("3.0.1", "https://github.com/mja65/Emu68-Imager-Software/releases/tag/v3.0.1"));
        Assert.True(vm.UpdateAvailable);
        Assert.Equal("Emu68 Imager 3.0.1 is available.", vm.UpdateText);
        Assert.EndsWith("/v3.0.1", vm.UpdateUrl);

        vm.DismissUpdateCommand.Execute(null);
        Assert.False(vm.UpdateAvailable);
    }

    [Fact]
    public void This_imagers_version_is_three_numbers_like_the_releases()
    {
        Assert.Equal(new Version(3, 0, 0), MainViewModel.CurrentVersion);
    }
}
