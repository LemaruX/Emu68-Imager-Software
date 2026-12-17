// Compares v3's screen mode files with the ones the current imager writes for the same choices
// (Display/Fixtures, made by docs/original-imager-tests/New-ScreenModeFixtures.ps1). Where the
// current imager is wrong, the test changes exactly those bytes and says so.
using System.Buffers.Binary;
using Emu68Imager.Core.Display;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Tests.Display;

public class ScreenModeFilesTests
{
    private static readonly InputDataSheet Sheet = InputDataSheet.LoadSnapshot();
    private static readonly ScreenModes Modes = ScreenModes.FromSheet(Sheet);

    private static readonly string[] ShortList = ["RTG:1920x1080", "RTG:1024x768", "1234x768", "RTG:320x200"];

    [Theory]
    [InlineData("rtg-720p", "VideoCore:1280x720 32bit BGRA (1280*720)", 24, false, false)]
    [InlineData("rtg-full", "VideoCore:1920x1080 32bit BGRA (1920*1080)", 24, true, true)]
    [InlineData("native-ocs", "PAL:High Res. (640*256)", 3, false, true)]
    [InlineData("native-ecs", "PAL:High Res. (640*256)", 4, false, true)]
    [InlineData("native-aga", "PAL:High Res. (640*256)", 8, false, true)]
    [InlineData("native-ecsmode", "DBLNTSC:High Res. No Flicker (640*400)", 2, false, true)]
    public void Files_match_the_current_imager(string name, string modeName, int depth, bool full, bool shortList)
    {
        var mode = Modes.WorkbenchModes.Single(m => m.FriendlyName == modeName);

        var files = ScreenModeFiles.Build(mode, depth, Modes.WorkbenchModes,
            shortList ? Resolutions(ShortList) : P96ResolutionSet.FromSheet(Sheet).Included, full);

        var folder = Path.Combine(AppContext.BaseDirectory, "Display", "Fixtures");
        var expected = Directory.GetFiles(folder, name + ".*")
            .ToDictionary(f => Path.GetFileName(f)[(name.Length + 1)..], File.ReadAllBytes);
        Assert.Equal(expected.Keys.Order().ToArray(), files.Keys.Select(k => Path.GetFileName(k)).Order().ToArray());

        if (mode.IsRtg)
        {
            // Item 3: the current imager adds 3 to the resolution's number, not 0x303.
            var user = expected["ScreenMode.prefs.User"].AsSpan(36);
            BinaryPrimitives.WriteUInt32BigEndian(user, BinaryPrimitives.ReadUInt32BigEndian(user) - 3 + 0x303);
            // Item 14: it gives the native fallback no size or depth.
            var fallback = expected["ScreenMode.prefs"];
            Assert.Equal(new byte[6], fallback[40..46]);
            new byte[] { 0x02, 0x80, 0x01, 0x00, 0x00, 0x03 }.CopyTo(fallback, 40);   // 640 x 256, depth 3
        }

        foreach (var (path, bytes) in files)
            Assert.True(expected[Path.GetFileName(path)].AsSpan().SequenceEqual(bytes), $"{name}: {path} differs");
    }

    [Fact]
    public void An_rtg_mode_needs_its_resolution_in_the_list()
    {
        var mode = Modes.WorkbenchModes.First(m => m.IsRtg && m.Width == 800);

        Assert.Throws<InvalidOperationException>(() =>
            ScreenModeFiles.Build(mode, 24, Modes.WorkbenchModes, Resolutions(ShortList), false));
    }

    private static List<P96Resolution> Resolutions(string[] values) => values.Select(v =>
    {
        var size = v.Replace("RTG:", "").Split('x');
        return new P96Resolution(v, v, int.Parse(size[0]), int.Parse(size[1]), !v.StartsWith("RTG:"));
    }).ToList();
}
