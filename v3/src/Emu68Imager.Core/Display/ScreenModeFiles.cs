// The files on the Workbench drive that set its screen mode, from the current imager's
// Write-ScreenModes. Two things are done differently, because the current imager gets them
// wrong (docs/ORIGINAL-IMAGER-ISSUES.md):
// - The RTG screen mode number is the 32-bit BGRA mode (+0x303), not the 8-bit one (+3).
// - With RTG, ScreenMode.prefs (the native fallback) gets the default native mode's size and
//   depth, not zeros.
using System.Buffers.Binary;
using System.Text;

namespace Emu68Imager.Core.Display;

public static class ScreenModeFiles
{
    private const uint Bgra32 = 0x303;

    private const string Picasso96 = "Devs/Picasso96Settings";
    private const string Prefs = "Prefs/Env-Archive/Sys/ScreenMode.prefs";

    /// <summary>The files, by their path on the Workbench drive.</summary>
    /// <param name="mode">The chosen Workbench screen mode.</param>
    /// <param name="depth">The chosen colour depth in bits.</param>
    /// <param name="allModes">Every Workbench mode, to find the default native one.</param>
    /// <param name="resolutions">The resolutions for the Picasso96 settings.</param>
    /// <param name="hasFullPicasso96">The user supplied the full Picasso96 (3.x) files.</param>
    public static IReadOnlyDictionary<string, byte[]> Build(
        WorkbenchScreenMode mode, int depth, IEnumerable<WorkbenchScreenMode> allModes,
        IReadOnlyList<P96Resolution> resolutions, bool hasFullPicasso96)
    {
        var files = new Dictionary<string, byte[]>
        {
            // The settings for the version in use, and for the other one beside it.
            [Picasso96] = P96SettingsFile.Write(resolutions, hasFullPicasso96),
            [Picasso96 + (hasFullPicasso96 ? "_P96v2" : "_P96v3")] = P96SettingsFile.Write(resolutions, !hasFullPicasso96),
        };

        if (mode.IsRtg)
        {
            var match = P96SettingsFile.Number(resolutions)
                .FirstOrDefault(r => r.Resolution.Width == mode.Width && r.Resolution.Height == mode.Height);
            if (match.Resolution is null)
                throw new InvalidOperationException(
                    $"The Picasso96 resolutions don't include {mode.Width}x{mode.Height}, the Workbench screen mode.");

            var native = allModes.First(m => !m.IsRtg && m.IsDefault);
            files[Prefs + ".User"] = ScreenModePrefs(match.DisplayId + Bgra32, mode.Width, mode.Height, depth);
            files[Prefs + ".UAE"] = ScreenModePrefs(Required(mode.UaeModeId, mode), mode.Width, mode.Height, depth);
            files[Prefs] = ScreenModePrefs(Required(native.ModeId, native), native.Width, native.Height, native.DefaultDepth);
        }
        else
        {
            files[Prefs + ".User"] = ScreenModePrefs(Required(mode.ModeId, mode), mode.Width, mode.Height, depth);
        }

        files["Prefs/Env-Archive/ScreenModeChipset"] = Encoding.Latin1.GetBytes(MinimumChipset(mode, depth));
        return files;
    }

    /// <summary>The least an Amiga needs for the mode at this depth: OCS, ECS, AGA or RTG.</summary>
    public static string MinimumChipset(WorkbenchScreenMode mode, int depth)
    {
        if (mode.Type is "AGA" or "RTG")
            return mode.Type;
        if (depth > (mode.MaxDepthEcs ?? 0))
            return "AGA";
        return depth > (mode.MaxDepthOcs ?? 0) ? "ECS" : mode.Type;
    }

    /// <summary>A ScreenMode.prefs file: an IFF "FORM PREF" with one SCRM chunk.</summary>
    public static byte[] ScreenModePrefs(uint displayId, int width, int height, int depth)
    {
        var file = new byte[48];
        "FORM"u8.CopyTo(file);
        BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(4), 40);
        "PREFSCRM"u8.CopyTo(file.AsSpan(8));
        BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(16), 28);
        // 16 reserved bytes, then:
        BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(36), displayId);
        BinaryPrimitives.WriteUInt16BigEndian(file.AsSpan(40), (ushort)width);
        BinaryPrimitives.WriteUInt16BigEndian(file.AsSpan(42), (ushort)height);
        BinaryPrimitives.WriteUInt16BigEndian(file.AsSpan(44), (ushort)depth);
        return file;                            // the last two bytes: no autoscroll
    }

    private static uint Required(uint? id, WorkbenchScreenMode mode) =>
        id ?? throw new InvalidOperationException($"The input data has no screen mode number for {mode.FriendlyName}.");
}
