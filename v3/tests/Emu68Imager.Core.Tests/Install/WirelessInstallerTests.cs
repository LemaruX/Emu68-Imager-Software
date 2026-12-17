// Putting the Wi-Fi settings on the Workbench drive. The file's bytes are checked against the
// current imager in Network/WirelessPrefsTests; this checks where it goes and when.
using Emu68Imager.Core.Install;
using Emu68Imager.Core.Network;

namespace Emu68Imager.Core.Tests.Install;

public sealed class WirelessInstallerTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    private string PrefsPath => Path.Combine(_dir.FullName, "System", "Prefs", "Env-Archive", "Sys", "wireless.prefs");

    [Fact]
    public void The_file_goes_in_env_archive_sys()
    {
        Assert.True(WirelessInstaller.Write("MyNetwork", "password123", new InterimDrives(_dir.FullName)));

        Assert.Equal(WirelessPrefs.Build("MyNetwork", "password123"), File.ReadAllBytes(PrefsPath));
    }

    [Theory]
    [InlineData("MyNetwork", "")]
    [InlineData(" ", "password123")]
    [InlineData(null, null)]
    public void Nothing_is_written_without_a_name_and_password(string? ssid, string? password)
    {
        Assert.False(WirelessInstaller.Write(ssid, password, new InterimDrives(_dir.FullName)));

        Assert.False(File.Exists(PrefsPath));
    }
}
