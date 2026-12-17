// What the current imager tells the user in its Run window before it starts (Get-OptionsBeforeRunningImage):
// the notes (the sheet's RunImageMessage for the Emu68 version, network stack and USB stack, then
// reminders about the screen mode and USB), and the list of choices, which is longer than the
// Review summary's first lines. Passwords are only ever reported as "set".
using Emu68Imager.Core.Display;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.Core.Install;

public static class PreRunInfo
{
    /// <summary>The notes to show before writing. Empty when none apply.</summary>
    public static IReadOnlyList<string> Notes(InputDataSheet sheet, SettingsFile f)
    {
        var notes = new List<string>();
        Add(notes, Message(sheet, "Emu68Versions", "Emu68VersionType", f.Get("Emu68VersionType")));
        Add(notes, Message(sheet, "NetworkStackVersions", "NetworkStack", f.Get("NetworkStack")));
        Add(notes, Message(sheet, "PoseidonVersions", "PoseidonVersion", f.Get("PoseidonVersion")));

        if (f.GetBool("InstallOSFiles") ?? true)
            switch (ChipsetMinimum(sheet, f))
            {
                case "RTG":
                    notes.Add("RTG screenmode chosen. Please ensure you have a monitor connected to the HDMI port on your Raspberry Pi");
                    break;
                case "AGA":
                    notes.Add("AGA screenmode chosen. Please ensure you are running on an Amiga 1200");
                    break;
                case "ECS":
                    notes.Add("ECS screenmode chosen. Please ensure you are running on an Amiga with an ECS Denise (or an Amiga 1200)");
                    break;
            }

        if (f.GetBool("EnableUSBStack") == true)
            notes.Add("You have enabled USB. Both Xhci.device (Pi4/CM4) and dwc2usb.device (Pi3) will be installed. Xhci.device currently requires Emu68 1.1");
        return notes;
    }

    /// <summary>
    /// The oldest hardware the chosen Workbench screen mode needs (Confirm-WBScreenModeRequirements):
    /// RTG or AGA as the mode says; otherwise AGA when the depth is beyond ECS, ECS when beyond OCS,
    /// else the mode's own type. Null when the mode isn't in the table.
    /// </summary>
    public static string? ChipsetMinimum(InputDataSheet sheet, SettingsFile f)
    {
        var rtg = f.Get("ScreenModeType") == "RTG";
        var mode = ScreenModes.FromSheet(sheet).WorkbenchModes
            .FirstOrDefault(m => m.IsRtg == rtg && m.FriendlyName == f.Get("ScreenModetoUseWB"));
        if (mode is null)
            return null;
        if (mode.Type is "AGA" or "RTG")
            return mode.Type;
        // The current imager compares with a blank as 0.
        var depth = f.GetInt("ScreenModeWBColourDepth") ?? mode.DefaultDepth;
        if (depth > (mode.MaxDepthEcs ?? 0))
            return "AGA";
        if (depth > (mode.MaxDepthOcs ?? 0))
            return "ECS";
        return mode.Type;
    }

    /// <summary>
    /// The lines the Review page adds to its summary, for a Workbench install, in the current imager's
    /// order. <paramref name="full"/> is the complete input data, if there is one yet (the Picasso96
    /// files are only looked for with it). <paramref name="notChecked"/> is what to say without it.
    /// </summary>
    public static IReadOnlyList<(string Label, string Value)> Details(
        InputDataSheet sheet, InputDataSheet? full, SettingsFile f, string existingApplicationsFolder,
        string notChecked = "not checked yet")
    {
        var rows = new List<(string, string)>();
        if (!(f.GetBool("InstallOSFiles") ?? true))
            return rows;
        var emu68 = f.Get("Emu68VersionType") ?? "";
        var stable = emu68 == "Release";
        var network = f.Get("NetworkStack") ?? "";

        if (!stable)
            rows.Add(("USB", Join($"USB stack {YesNo(f.GetBool("EnableUSBStack"))}", Named("Poseidon", f.Get("PoseidonVersion")))));

        var files = new List<string>();
        if (network == "Roadshow - Demo")
            files.Add($"Roadshow full files {Found(UserFiles.FindRoadshow(existingApplicationsFolder))}");
        else if (network == "Miami - Demo")
            files.Add($"Miami full files {Found(UserFiles.FindMiami(existingApplicationsFolder))}");
        files.Add(full is null ? $"Picasso96 full files {notChecked}" : $"Picasso96 full files {Found(FindPicasso(full, f, existingApplicationsFolder))}");
        rows.Add(("Your own files", Join([.. files])));

        var ssid = f.Get("SSID") ?? "";
        var password = f.Get("WifiPassword") ?? "";
        rows.Add(("Wi-Fi", (string.IsNullOrWhiteSpace(ssid), string.IsNullOrWhiteSpace(password)) switch
        {
            (false, false) => $"{ssid} (password set)",
            (true, true) => "Not configured",
            _ => "Not used: both the network name and the password must be set",
        }));

        rows.Add(("Screen type", f.Get("ScreenModeType") ?? ""));
        rows.Add(("Boot options", Join(
            $"Unicam {YesNo(f.GetBool("UnicamEnabled"))}",
            $"Bup test {YesNo(f.GetBool("EnableBupTest"))}",
            $"SD low speed {YesNo(f.GetBool("SDLowSpeed"))}")));
        if (!stable)
            rows.Add(("Hardware options", Join(
                f.GetBool("SDOverClock") == true ? $"SD overclock {f.Get("SDOverClockSpeed")}" : "SD overclock off",
                $"Agnus {Or(f.Get("AgnusType"), "not configured")}",
                $"SCSI {(f.GetBool("SCSIDeviceDisabled") == true ? "disabled" : "enabled")}",
                $"DMA {YesNo(f.GetBool("DMAEnabled"))}",
                $"IRQ {YesNo(f.GetBool("IRQEnabled"))}")));
        return rows;
    }

    private static string? FindPicasso(InputDataSheet full, SettingsFile f, string folder)
    {
        try { return UserFiles.FindPicasso96(folder, full, InstallSetup.Choices(f, full)); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    private static string? Message(InputDataSheet sheet, string table, string column, string? value) =>
        string.IsNullOrEmpty(value) ? null : sheet[table].FirstOrDefault(r => r[column] == value)?["RunImageMessage"];

    private static void Add(List<string> notes, string? text)
    {
        if (!string.IsNullOrWhiteSpace(text))
            notes.Add(text.Trim());
    }

    private static string Found(string? path) => path is null ? "not found" : "found";
    private static string YesNo(bool? value) => value == true ? "on" : "off";
    private static string Named(string what, string? version) => string.IsNullOrEmpty(version) ? "" : $"{what} {version}";
    private static string Or(string? text, string otherwise) => string.IsNullOrEmpty(text) ? otherwise : text;
    private static string Join(params string?[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
}
