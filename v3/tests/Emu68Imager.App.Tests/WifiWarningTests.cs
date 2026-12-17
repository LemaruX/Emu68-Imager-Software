// The warning under the Wi-Fi fields, for characters the Amiga may not get as typed and for a
// password of a length WPA doesn't allow.
using Emu68Imager.App.ViewModels;

namespace Emu68Imager.App.Tests;

public class WifiWarningTests
{
    private static SoftwareViewModel WithNetwork(string ssid, string password)
    {
        var vm = new SoftwareViewModel();
        vm.SelectedNetworkStack = vm.NetworkStacks.First(s => s.Value.Length > 0);
        vm.Ssid = ssid;
        vm.WifiPassword = password;
        return vm;
    }

    [Fact]
    public void Plain_names_and_passwords_get_no_warning() =>
        Assert.False(WithNetwork("My Network 5G", "p@ss;word \"1\" ~").HasWifiWarning);

    [Theory]
    [InlineData("John\u2019s iPhone", "password123")]
    [InlineData("Home", "caf\u00e9 password")]
    [InlineData("Home", "pound\u00a3sign")]
    public void Characters_beyond_plain_ascii_in_either_field_get_the_warning(string ssid, string password)
    {
        var vm = WithNetwork(ssid, password);

        Assert.True(vm.HasWifiWarning);
        Assert.Equal("Some special characters may stop Wi-Fi connecting.", vm.WifiWarning);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(64)]
    public void A_password_of_the_wrong_length_gets_the_warning(int length) =>
        Assert.Equal("A Wi-Fi password is normally 8 to 63 characters.", WithNetwork("Home", new string('a', length)).WifiWarning);

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(63)]
    public void A_blank_password_or_one_of_an_allowed_length_gets_no_warning(int length) =>
        Assert.False(WithNetwork("Home", new string('a', length)).HasWifiWarning);
}
