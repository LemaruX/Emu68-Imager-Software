// Screen modes for the Raspberry Pi and for Workbench, from the input data (ScreenModes and
// ScreenModesWB tables), with the rules the current imager applies (Update-UI.ps1 and
// Confirm-WBScreenModeRequirements.ps1):
// - Native (Amiga chipset) output offers the native modes. Each mode says how many bitplanes
//   (colour depth in bits) it can show on OCS, ECS and AGA; a blank means the mode doesn't
//   exist on that chipset.
// - RTG output offers the RTG modes that fit inside the Pi's screen mode (all of them when the
//   Pi mode is Automatic). The imager gives every resolution 8, 16, 24 and 32-bit modes in
//   Devs:Picasso96Settings (Get-P96Settings.ps1), but a Workbench screen can only be 8, 16 or
//   24-bit: tested on AmigaOS 3.2 with Picasso96 2.490 (WinUAE uaegfx), opening a screen on the
//   "32bit" mode gives a 24-bit bitmap, and asking for depth 32 fails with OSERR_TOODEEP on every
//   mode. The input data's DefaultDepth is the starting choice.
// - Choosing a Workbench mode sets the colour depth to that mode's default.
using System.Globalization;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Display;

public enum Chipset { Ocs, Ecs, Aga }

/// <param name="Name">Saved as ScreenModetoUse, e.g. "1920*1080-60" or "Auto".</param>
/// <param name="FriendlyName">Shown, and saved as ScreenModetoUseFriendlyName, e.g. "1080p 60hz".</param>
/// <param name="Width">Null for Automatic.</param>
public sealed record PiScreenMode(string Name, string FriendlyName, int? Width, int? Height)
{
    public bool IsAutomatic => Width is null || Height is null;
}

/// <param name="FriendlyName">Shown, and saved as ScreenModetoUseWB.</param>
/// <param name="Type">OCS, ECS, AGA or RTG: the oldest chipset the mode exists on, or RTG.</param>
public sealed record WorkbenchScreenMode(
    string FriendlyName, bool IsRtg, string Type, bool IsDefault, int Width, int Height,
    int? MaxDepthOcs, int? MaxDepthEcs, int? MaxDepthAga, int DefaultDepth, bool CanChangeDepth)
{
    /// <summary>The colour depths (in bits) this mode can be set to.</summary>
    public IReadOnlyList<int> Depths
    {
        get
        {
            if (IsRtg)
                return ScreenModes.P96Depths;
            if (!CanChangeDepth)
                return [DefaultDepth];
            var max = new[] { MaxDepthOcs, MaxDepthEcs, MaxDepthAga }.Max() ?? DefaultDepth;
            return Enumerable.Range(1, max).ToList();
        }
    }

    /// <summary>The chipsets that can show this mode at this depth. Empty for RTG modes, which don't use the chipset.</summary>
    public IReadOnlyList<Chipset> ChipsetsFor(int depth)
    {
        if (IsRtg)
            return [];
        var chipsets = new List<Chipset>();
        if (depth <= MaxDepthOcs) chipsets.Add(Chipset.Ocs);
        if (depth <= MaxDepthEcs) chipsets.Add(Chipset.Ecs);
        if (depth <= MaxDepthAga) chipsets.Add(Chipset.Aga);
        return chipsets;
    }

    /// <summary>Which Amigas can show the mode at all, e.g. "ECS or AGA".</summary>
    public string ChipsetText => IsRtg ? "RTG" : ScreenModes.DescribeChipsets(ChipsetsFor(1));
}

public sealed class ScreenModes
{
    /// <summary>The depths a Workbench screen can have on an RTG mode. (The 32-bit modes in
    /// Picasso96Settings open as 24-bit screens; depth 32 is refused.)</summary>
    public static readonly IReadOnlyList<int> P96Depths = [8, 16, 24];

    public const string CustomName = "Custom";
    public const string CustomFriendlyName = "Custom ScreenMode";

    // Limits of the custom Pi screen mode, as the current imager checks them.
    public const int CustomMinWidth = 800, CustomMaxWidth = 3840;
    public const int CustomMinHeight = 600, CustomMaxHeight = 2160;
    public const int CustomMinFramerate = 24, CustomMaxFramerate = 120;

    public ScreenModes(IReadOnlyList<PiScreenMode> piModes, IReadOnlyList<WorkbenchScreenMode> workbenchModes)
    {
        PiModes = piModes;
        WorkbenchModes = workbenchModes;
    }

    public IReadOnlyList<PiScreenMode> PiModes { get; }
    public IReadOnlyList<WorkbenchScreenMode> WorkbenchModes { get; }

    public static ScreenModes FromSheet(InputDataSheet sheet)
    {
        var pi = sheet["ScreenModes"]
            .Select(r => new PiScreenMode(r["Name"], r["FriendlyName"], r.GetInt("Width"), r.GetInt("Height")))
            .ToList();
        var workbench = sheet["ScreenModesWB"]
            .Select(r => new WorkbenchScreenMode(
                r["FriendlyName"], r.GetBool("RTG"), r["Type"], r.GetBool("DefaultMode"),
                r.GetInt("Width") ?? 0, r.GetInt("Height") ?? 0,
                r.GetInt("MaxDepthOCS"), r.GetInt("MaxDepthECS"), r.GetInt("MaxDepthAGA"),
                r.GetInt("DefaultDepth") ?? 8, r.GetBool("CanOverrideDefaultDepth")))
            .ToList();
        return new ScreenModes(pi, workbench);
    }

    /// <summary>
    /// The Workbench modes for the output. For RTG, only the modes that fit in the Pi's screen,
    /// given by its width and height (null for Automatic, which allows every mode).
    /// </summary>
    public IReadOnlyList<WorkbenchScreenMode> WorkbenchModesFor(bool rtg, int? piWidth, int? piHeight) =>
        WorkbenchModes
            .Where(m => m.IsRtg == rtg)
            .Where(m => !rtg || piWidth is null || piHeight is null || (m.Width <= piWidth && m.Height <= piHeight))
            .ToList();

    /// <summary>
    /// The mode to pick when the list changes and the chosen one isn't in it: the default mode,
    /// or for RTG in a fixed Pi mode, the largest that fits, as the current imager picks.
    /// </summary>
    public static WorkbenchScreenMode? DefaultFrom(IReadOnlyList<WorkbenchScreenMode> modes, bool rtg, bool piIsAutomatic)
    {
        if (rtg && !piIsAutomatic)
            return modes.OrderByDescending(m => m.Height).ThenByDescending(m => m.Width).FirstOrDefault();
        return modes.FirstOrDefault(m => m.IsDefault) ?? modes.FirstOrDefault();
    }

    /// <summary>
    /// The number of colours at a depth: "256", "65,536", "16.7 million". 32-bit modes have the
    /// same colours as 24-bit; the other 8 bits aren't colour.
    /// </summary>
    public static string ColourCount(int bits)
    {
        var colours = 1L << Math.Min(bits, 24);
        return colours >= 1_000_000
            ? (Math.Truncate(colours / 100_000.0) / 10).ToString("0.#", CultureInfo.InvariantCulture) + " million"
            : colours.ToString("N0", CultureInfo.InvariantCulture);
    }

    public static string DescribeChipsets(IReadOnlyList<Chipset> chipsets) => chipsets.Count switch
    {
        0 => "no Amiga chipset",
        3 => "all Amigas (OCS, ECS and AGA)",
        1 => $"{Name(chipsets[0])} only",
        _ => string.Join(" or ", chipsets.Select(Name)),
    };

    private static string Name(Chipset c) => c switch
    {
        Chipset.Ocs => "OCS",
        Chipset.Ecs => "ECS",
        _ => "AGA",
    };
}
