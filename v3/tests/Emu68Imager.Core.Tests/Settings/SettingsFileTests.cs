// The fixtures were saved by the current imager's own save code (Fixtures/Make-Fixtures.ps1),
// so matching them byte for byte means files pass between the two imagers unchanged.
using System.Text;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.Core.Tests.Settings;

public class SettingsFileTests
{
    private static string Fixture(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Settings", "Fixtures", name);

    private static byte[] WriteToBytes(SettingsFile file)
    {
        using var stream = new MemoryStream();
        SettingsFileFormat.Write(file, stream);
        return stream.ToArray();
    }

    private static SettingsFile ReadBytes(byte[] bytes) => SettingsFileFormat.Read(new MemoryStream(bytes));

    [Theory]
    [InlineData("fresh-start.e68")]
    [InlineData("full-setup.e68")]
    public void A_file_from_the_current_imager_saves_back_byte_for_byte(string name)
    {
        var original = File.ReadAllBytes(Fixture(name));
        var file = SettingsFileFormat.Load(Fixture(name));

        Assert.Equal(original, WriteToBytes(file));
    }

    [Fact]
    public void A_new_file_matches_what_the_current_imager_saves_before_any_choice()
    {
        var original = File.ReadAllBytes(Fixture("fresh-start.e68"));

        Assert.Equal(original, WriteToBytes(SettingsFile.CreateNew()));
    }

    [Fact]
    public void Settings_are_read_by_name()
    {
        var file = SettingsFileFormat.Load(Fixture("full-setup.e68"));

        Assert.Equal(new Version(2, 3), file.Version);
        Assert.Equal("Home Network", file.Get("SSID"));
        Assert.Equal("p@ss word!", file.Get("WifiPassword"));
        Assert.Equal(@"C:\Amiga\OS 3.2.3", file.Get("InstallMediaLocation"));
        Assert.Equal(@"\\.\PhysicalDrive2", file.Get("OutputPath"));
        Assert.True(file.GetBool("RunParallel"));
        Assert.False(file.GetBool("SDLowSpeed"));
        Assert.Equal(100, file.GetInt("SDOverClockSpeed"));
        Assert.Equal(0.3, file.GetDouble("UnicamBParameter"));
        Assert.Equal(["English", "French", "German"], file.Languages);
    }

    [Fact]
    public void Empty_settings_read_as_empty_and_unknown_ones_as_null()
    {
        var file = SettingsFileFormat.Load(Fixture("fresh-start.e68"));

        Assert.Equal("", file.Get("SSID"));
        Assert.Null(file.GetBool("SDLowSpeed"));
        Assert.Null(file.Get("NoSuchSetting"));
        Assert.Empty(file.Languages); // the current imager would wrongly add "LanguagesDetails" here
        Assert.Empty(file.GptMbrPartitions.Rows);
        Assert.Empty(file.Packages.Rows);
    }

    [Fact]
    public void Tables_are_read_by_column_name()
    {
        var file = SettingsFileFormat.Load(Fixture("full-setup.e68"));

        Assert.Equal("16840130560", file.GptMbrDisk.Rows.Single()["DiskSizeBytes"]);

        Assert.Equal(3, file.GptMbrPartitions.Rows.Count);
        var boot = file.GptMbrPartitions.Rows[0];
        Assert.Equal("EMU68BOOT", boot["VolumeName"]);
        Assert.Equal("FAT32", boot["PartitionSubType"]);
        Assert.Equal("", boot["ImportedFilesPath"]); // the header has a trailing space

        var work = file.AmigaPartitions.Rows[1];
        Assert.Equal("WPF_DP_Partition_MBR_2_AmigaDisk_Partition_2", work["Name"]);
        Assert.Equal("DH1", work["DeviceName"]);
        Assert.Equal(@"PFS\3", work["DosType"]);
        Assert.Equal("-1", work["Priority"]);
        Assert.Equal(@"C:\Amiga\My Files", work["ImportedFilesPath"]);

        var amp = file.Packages.Rows.Single(r => r["PackageName"] == "AmigaAmp");
        Assert.Equal(@"Music\AmigaAmp", amp["PackageUserPath"]);
        Assert.Equal("True", amp["PackageNameUserSelected"]);

        Assert.Equal(@"C:\Amiga\Kickstarts\A1200.47.115.rom", file.Kickstarts.Rows.Single()["KickstartPath"]);
        Assert.Equal(2, file.InstallMedia.Rows.Count);
    }

    [Theory]
    [InlineData("pass;word")]
    [InlineData("\"quoted\" start")]
    [InlineData("mid\"dle")]
    [InlineData("ünïcödé ✓")]
    public void Awkward_values_survive_a_save_and_load(string value)
    {
        var file = SettingsFile.CreateNew();
        file.Set("WifiPassword", value);

        var loaded = ReadBytes(WriteToBytes(file));

        Assert.Equal(value, loaded.Get("WifiPassword"));
    }

    [Fact]
    public void A_value_with_a_semicolon_is_written_in_quotes()
    {
        var file = SettingsFile.CreateNew();
        file.Set("SSID", "a;b");

        var text = Encoding.Unicode.GetString(WriteToBytes(file));

        Assert.Contains("\r\nSetting;SSID;\"a;b\"\r\n", text);
    }

    [Fact]
    public void Rows_added_in_v3_are_written_with_the_default_columns()
    {
        var file = SettingsFile.CreateNew();
        var row = file.Packages.AddRow();
        row["PackageName"] = "WHDLoad";
        row["UserDefinableInstallPath"] = "False";

        var loaded = ReadBytes(WriteToBytes(file));

        var read = loaded.Packages.Rows.Single();
        Assert.Equal("WHDLoad", read["PackageName"]);
        Assert.Equal("False", read["UserDefinableInstallPath"]);
        Assert.Equal("", read["PackageAuthor"]);
    }

    [Fact]
    public void Setting_a_new_setting_adds_it()
    {
        var file = SettingsFile.CreateNew();
        file.SetBool("SomethingNew", true);

        Assert.True(ReadBytes(WriteToBytes(file)).GetBool("SomethingNew"));
    }

    private static string? PackageDescription(SettingsFile file) =>
        file.Packages.Rows.Single(r => r["PackageName"] == "HippoPlayer")["PackageNameDescription"];

    [Fact]
    public void Files_without_a_byte_order_mark_still_load()
    {
        var text = Encoding.Unicode.GetString(File.ReadAllBytes(Fixture("full-setup.e68"))).TrimStart('\uFEFF');

        var utf8 = ReadBytes(new UTF8Encoding(false).GetBytes(text.Replace("\r\n", "\n")));
        var latin1 = ReadBytes(Encoding.Latin1.GetBytes(text));

        Assert.Equal("Lecteur de modules français", PackageDescription(utf8));
        Assert.Equal("Lecteur de modules français", PackageDescription(latin1));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Hello\r\nWorld\r\n")]
    [InlineData("Version: 2.3\r\nSomething else\r\n")]
    public void Other_files_are_refused(string text)
    {
        var bytes = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(text)).ToArray();

        var error = Assert.Throws<SettingsFileException>(() => ReadBytes(bytes));
        Assert.Equal("This is not an Emu68 Imager settings file.", error.Message);
    }

    [Fact]
    public void Files_from_a_newer_imager_load_but_say_so()
    {
        var text = "Version: 2.4\r\n" + SettingsFile.WarningLine + "\r\nSettingHeader;Type;Setting;Value\r\nSetting;SSID;x\r\n";

        var file = ReadBytes(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(text)).ToArray());

        Assert.True(file.IsNewerThanFormat);
        Assert.Equal("x", file.Get("SSID"));
    }

    [Fact]
    public void Saving_replaces_the_file_and_leaves_nothing_behind()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(dir.FullName, "my settings.e68");
            File.WriteAllText(path, "old");

            var file = SettingsFile.CreateNew();
            file.Set("SSID", "new");
            SettingsFileFormat.Save(file, path);

            Assert.Equal("new", SettingsFileFormat.Load(path).Get("SSID"));
            Assert.Single(dir.GetFiles());
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }
}
