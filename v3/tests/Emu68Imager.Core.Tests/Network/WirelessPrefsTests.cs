// Compares v3's Wi-Fi settings file with the one the current imager writes for the same name and
// password (Network/Fixtures, made by docs/original-imager-tests/New-WirelessPrefsFixtures.ps1).
using Emu68Imager.Core.Network;

namespace Emu68Imager.Core.Tests.Network;

public class WirelessPrefsTests
{
    [Theory]
    [InlineData("plain", "MyNetwork", "password123")]
    [InlineData("awkward", " Caf\u00e9 \"5G\" ", "a;b\\c \"d\" \u0142 \u0436 \u20ac")]
    public void The_file_matches_the_current_imager(string name, string ssid, string password)
    {
        var expected = File.ReadAllBytes(
            Path.Combine(AppContext.BaseDirectory, "Network", "Fixtures", name + ".wireless.prefs"));

        Assert.Equal(expected, WirelessPrefs.Build(ssid, password));
    }

    [Theory]
    [InlineData("", "password123")]
    [InlineData("MyNetwork", "")]
    [InlineData("   ", "password123")]
    [InlineData("MyNetwork", null)]
    public void There_is_no_file_unless_both_are_filled_in(string? ssid, string? password) =>
        Assert.Null(WirelessPrefs.Build(ssid, password));
}
