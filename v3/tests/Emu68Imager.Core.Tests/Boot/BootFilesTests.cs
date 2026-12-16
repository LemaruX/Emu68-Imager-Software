// config.txt and cmdline.txt against files made by the current imager's own Get-ConfigTXT,
// Get-CmdlineTXT and Export-TextFile with the same settings
// (docs/original-imager-tests/New-BootFileFixtures.ps1). They must match byte for byte.
using Emu68Imager.Core.Boot;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Tests.Boot;

public class BootFilesTests
{
    private static readonly string Fixtures = Path.Combine(AppContext.BaseDirectory, "Boot", "Fixtures");
    private static readonly IReadOnlyList<InputDataRow> ScreenModes = InputDataSheet.LoadSnapshot()["ScreenModes"];
    private static readonly DateTime Date = new(2026, 12, 16, 12, 0, 0);

    private sealed record Case(string Template, string Rom, string Custom, BootSettings Settings);

    private static readonly Dictionary<string, Case> Cases = new()
    {
        ["release-unicam"] = new("configlegacy.txt", "A1200.47.111.rom", "", new BootSettings
        {
            ImagerVersion = "2.3", PreparedOn = Date, InstallOsFiles = true, KickstartVersion = new Version(3, 2, 2, 1),
            SdLowSpeed = true, UnicamEnabled = true, UnicamStartOnBoot = true, UnicamScalingType = "Smooth",
            UnicamB = "250", UnicamC = "375", UnicamScanLinesNonLaced = "2", UnicamScanLinesLaced = "3",
            UnicamDeviceType = "ft", AgnusType = "PAL", ScreenMode = "1920*1080-60",
        }),
        ["wip-custom"] = new("config11.txt", "A1200.47.111.rom", "", new BootSettings
        {
            ImagerVersion = "2.3", PreparedOn = Date, InstallOsFiles = true, KickstartVersion = new Version(3, 2, 2, 1),
            UnicamEnabled = true, UnicamScalingType = "Integer", UnicamB = "0", UnicamC = "0", UnicamDeviceType = "c790",
            ScsiDisabled = true, AgnusType = "NTSC", DmaEnabled = true, IrqEnabled = true, SdOverclockSpeed = "100",
            ScreenMode = "Custom", CustomWidth = "1280", CustomHeight = "1024", CustomFrameRate = "75",
            CustomAspect = "5:4", CustomMargins = "Enabled", CustomInterlace = "Progressive", CustomBlanking = "Reduced",
        }),
        ["wip-plain"] = new("config11.txt", "A1200.47.111.rom", "Kickstarts/Custom.rom", new BootSettings
        {
            ImagerVersion = "2.3", PreparedOn = Date, InstallOsFiles = false, KickstartVersion = new Version(3, 1),
            AgnusType = "PAL", ScreenMode = "Auto",
        }),
    };

    public static TheoryData<string, bool> All()
    {
        var data = new TheoryData<string, bool>();
        foreach (var name in Cases.Keys)
        {
            data.Add(name, true);
            data.Add(name, false);
        }
        return data;
    }

    private static string Template(string name) => File.ReadAllText(Path.Combine(Fixtures, name));

    private static byte[] Expected(string file) => File.ReadAllBytes(Path.Combine(Fixtures, "Expected", file));

    private static void SameBytes(byte[] expected, byte[] actual, string file)
    {
        if (expected.SequenceEqual(actual)) return;
        var e = System.Text.Encoding.UTF8.GetString(expected).Split('\n');
        var a = System.Text.Encoding.UTF8.GetString(actual).Split('\n');
        int line = 0;
        while (line < Math.Min(e.Length, a.Length) && e[line] == a[line]) line++;
        Assert.Fail($"{file} differs at line {line + 1}:\n expected: [{(line < e.Length ? e[line] : "<end>")}]\n actual:   [{(line < a.Length ? a[line] : "<end>")}]");
    }

    [Theory]
    [MemberData(nameof(All))]
    public void Config_txt_matches_the_current_imager(string name, bool withBuptest)
    {
        var c = Cases[name];
        var text = BootFiles.ConfigTxt(Template(c.Template), c.Settings, withBuptest, c.Rom, c.Custom, ScreenModes);
        var file = withBuptest ? $"{name}.config.txt" : $"{name}.config.nobuptest.txt";
        SameBytes(Expected(file), BootFiles.Encode(text), file);
    }

    [Theory]
    [MemberData(nameof(All))]
    public void Cmdline_txt_matches_the_current_imager(string name, bool withBuptest)
    {
        var c = Cases[name];
        var text = BootFiles.CmdlineTxt(Template("cmdline.txt"), c.Settings, withBuptest);
        var file = withBuptest ? $"{name}.cmdline.txt" : $"{name}.cmdline.nobuptest.txt";
        SameBytes(Expected(file), BootFiles.Encode(text), file);
    }

    [Fact]
    public void A_scan_line_of_zero_on_both_sliders_is_left_out_of_cmdline_txt_as_the_current_imager_does()
    {
        var s = Cases["release-unicam"].Settings with { UnicamScanLinesNonLaced = "0", UnicamScanLinesLaced = "0" };
        Assert.DoesNotContain("scanline=", BootFiles.CmdlineTxt("[CMDLINE]", s, true));
        Assert.Contains("dtparam=sc=0", BootFiles.ConfigTxt("[DTOVERLAY_UNICAM]", s, true, "x.rom", "", []));
    }
}
