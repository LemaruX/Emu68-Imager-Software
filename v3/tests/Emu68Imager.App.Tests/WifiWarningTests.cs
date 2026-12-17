// The warning under the Wi-Fi fields, for characters the Amiga may not get as typed.
using Emu68Imager.App.ViewModels;

namespace Emu68Imager.App.Tests;

public class WifiWarningTests
{
    private static SoftwareViewModel WithNetwork(string ssid, string password)
    {
        var vm = new SoftwareViewModel();
        vm.SelectedNetworkStack = vm.NetworkStacks.First(_ => { vm.SelectedNetworkStack = _; return vm.HasNetwork; });
        vm.Ssid = ssid;
        vm.WifiPassword = password;
        return vm;
    }

    [Fact]
    public void Plain_names_and_passwords_get_no_warning() =>
        Assert.False(WithNetwork("My Network 5G", "p@ss;word \"1\" ~").HasWifiWarning);

    [Fact]
    public void The_name_s_unusual_characters_are_shown()
    {
        var vm = WithNetwork("John\u2019s iPhone", "password123");

        Assert.True(vm.HasWifiWarning);
        Assert.Equal("\u2019 in the Wi-Fi name may stop it connecting.", vm.WifiWarning);
    }

    [Fact]
    public void The_password_s_characters_are_not_shown()
    {
        var vm = WithNetwork("Home", "caf\u00e9 password");

        Assert.True(vm.HasWifiWarning);
        Assert.Equal("A special character in the password may stop Wi-Fi connecting.", vm.WifiWarning);
        Assert.DoesNotContain("\u00e9", vm.WifiWarning);
    }
}
