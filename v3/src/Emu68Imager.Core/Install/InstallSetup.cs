// Works out a whole install from the choices on the pages, as they are saved in a settings file
// (the current imager runs from the same values, its GUIActions). The folders are searched here, as
// the current imager does when Run is pressed (Get-OptionsBeforeRunningImage, the Check buttons):
// the Kickstart ROMs, the install media and the user's own Roadshow, Miami and Picasso96.
using System.Globalization;
using Emu68Imager.Core.Boot;
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.Display;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.Core.Install;

public static class InstallSetup
{
    /// <param name="sheet">The full input data, with the file tables.</param>
    /// <param name="p96Resolutions">The Picasso96 resolutions chosen. Settings files don't keep them.</param>
    /// <param name="unicamDeviceType">"ft" or "c790". Settings files don't keep it either.</param>
    /// <param name="imagerVersion">Written into config.txt, cmdline.txt and the scripts the imager changes.</param>
    public static InstallRequest FromSettings(SettingsFile file, InputDataSheet sheet, AppFolders folders,
        IReadOnlyList<P96Resolution> p96Resolutions, string unicamDeviceType, string imagerVersion, DateTime now)
    {
        var version = Version(sheet, file.Get("KickstartVersiontoUse") ?? "");
        var installOs = file.GetBool("InstallOSFiles") ?? true;
        var emu68 = file.Get("Emu68VersionType") ?? "";
        var network = installOs ? file.Get("NetworkStack") ?? "" : "";
        var layout = DiskLayout.Load(file, type => DiskSetup.For(type, sheet))
                     ?? throw new InvalidOperationException("No disk has been set up.");
        var diskType = layout.Type == DiskType.Gpt ? "GPT" : "MBR";

        var choices = Choices(file, sheet);
        var (languages, iconSet) = (choices.Languages, choices.IconSet);

        // Only looked for with the Workbench install, and Roadshow and Miami only for their demo choice.
        var userFiles = new Dictionary<string, string>();
        if (installOs)
        {
            if (network == "Roadshow - Demo" && UserFiles.FindRoadshow(folders.ExistingApplications) is { } roadshow)
                userFiles["Roadshow - Full"] = roadshow;
            if (network == "Miami - Demo" && UserFiles.FindMiami(folders.ExistingApplications) is { } miami)
                userFiles["Miami - Full"] = miami;
            if (UserFiles.FindPicasso96(folders.ExistingApplications, sheet, choices) is { } picasso)
                userFiles["Picasso96 - Full"] = picasso;
        }

        var context = new PackageContext(version, emu68, network, file.GetBool("EnableUSBStack") ?? false,
            file.Get("PoseidonVersion") ?? "")
        {
            MuiVersion = file.Get("MUIVersion") ?? "",
            AhiVersion = file.Get("AHIVersion") ?? "",
            DiskType = diskType,
            InstallOsFiles = installOs,
            FullPicasso96 = userFiles.ContainsKey("Picasso96 - Full"),
            RoadshowFiles = userFiles.ContainsKey("Roadshow - Full"),
            MiamiFiles = userFiles.ContainsKey("Miami - Full"),
        };

        var rows = file.Packages.Rows;
        var ticked = rows.Where(r => SettingsFile.ParseBool(r["PackageNameUserSelected"]) == true).Select(r => r["PackageName"] ?? "");
        var locations = rows.Select(r => new PackageLocation(r["PackageName"] ?? "", r["PackageDefaultDrive"] ?? "",
            r["PackageDefaultPath"] ?? "", r["PackageUserDrive"] ?? "", r["PackageUserPath"] ?? "")).ToList();

        var (needed, media) = installOs ? FindMedia(sheet, choices, diskType, Chosen(file.Get("InstallMediaLocation"), folders.InstallMedia))
            : ([], []);

        var rtg = file.Get("ScreenModeType") == "RTG";
        var screenMode = ScreenModes.FromSheet(sheet).WorkbenchModes
            .FirstOrDefault(m => m.IsRtg == rtg && m.FriendlyName == file.Get("ScreenModetoUseWB"));

        return new InstallRequest
        {
            Sheet = sheet,
            Context = context,
            Packages = PackageCatalog.ToInstall(sheet, context, ticked),
            Layout = layout,
            Boot = Boot(file, version, installOs, imagerVersion, now) with { UnicamDeviceType = unicamDeviceType },
            Kickstarts = FindKickstarts(sheet, version, Chosen(file.Get("ROMLocation"), folders.Kickstarts)),
            DownloadsFolder = folders.Downloads,
            WorkFolder = folders.InterimAmigaDrives,
            BusTest = file.GetBool("EnableBupTest") ?? false,
            Languages = languages,
            IconSet = iconSet,
            Locations = locations,
            MediaNeeded = needed,
            Media = media,
            UserFiles = userFiles,
            ScreenMode = screenMode,
            ColourDepth = file.GetInt("ScreenModeWBColourDepth") ?? screenMode?.DefaultDepth ?? 0,
            P96Resolutions = p96Resolutions,
            Ssid = file.Get("SSID"),
            WifiPassword = file.Get("WifiPassword"),
            WorkbenchBackdrop = file.GetBool("WorkbenchBackDropEnabled") ?? false,
        };
    }

    private static BootSettings Boot(SettingsFile f, string version, bool installOs, string imagerVersion, DateTime now) => new()
    {
        ImagerVersion = imagerVersion,
        PreparedOn = now,
        InstallOsFiles = installOs,
        KickstartVersion = System.Version.TryParse(version, out var v) ? v : null,
        SdLowSpeed = f.GetBool("SDLowSpeed") ?? false,
        DmaEnabled = f.GetBool("DMAEnabled") ?? false,
        IrqEnabled = f.GetBool("IRQEnabled") ?? false,
        // The current imager clears the speed when the box is unticked; a file may still hold one.
        SdOverclockSpeed = f.GetBool("SDOverClock") == true ? f.Get("SDOverClockSpeed") ?? "" : "",
        ScsiDisabled = f.GetBool("SCSIDeviceDisabled") ?? false,
        AgnusType = f.Get("AgnusType") ?? "",
        UnicamEnabled = f.GetBool("UnicamEnabled") ?? false,
        UnicamStartOnBoot = f.GetBool("UnicamStartonBoot") ?? false,
        UnicamScalingType = f.Get("UnicamScalingType") ?? "",
        UnicamB = f.Get("UnicamBParameter") ?? "",
        UnicamC = f.Get("UnicamCParameter") ?? "",
        UnicamScanLinesNonLaced = f.Get("UnicamScanLinesNonLaced") ?? "",
        UnicamScanLinesLaced = f.Get("UnicamScanLinesLaced") ?? "",
        ScreenMode = f.Get("ScreenModetoUse") ?? "",
        CustomWidth = f.Get("CustomScreenMode_Width") ?? "",
        CustomHeight = f.Get("CustomScreenMode_Height") ?? "",
        CustomFrameRate = f.Get("CustomScreenMode_Framerate") ?? "",
        CustomAspect = f.Get("CustomScreenMode_Aspect") ?? "",
        CustomMargins = f.Get("CustomScreenMode_Margins") ?? "",
        CustomInterlace = f.Get("CustomScreenMode_Interlace") ?? "",
        CustomBlanking = f.Get("CustomScreenMode_RB") ?? "",
    };

    // A folder that isn't there (saved on another computer, say) is searched as an empty one.

    /// <summary>The Kickstart ROMs in a folder (Compare-KickstartHashes).</summary>
    public static KickstartSearch FindKickstarts(InputDataSheet sheet, string kickstartVersion, string folder) =>
        Directory.Exists(folder) ? KickstartFinder.Find(folder, sheet, kickstartVersion) : new([], [], KickstartSearchLimit.None);

    /// <summary>The install media the choices need, and what was found of them in a folder.</summary>
    /// <param name="diskType">"MBR" or "GPT".</param>
    public static (IReadOnlyList<InstallMediaNeeded> Needed, IReadOnlyList<FoundMedia> Found) FindMedia(
        InputDataSheet sheet, FileChoices choices, string diskType, string folder)
    {
        var needed = InstallMediaFinder.Needed(sheet, choices, diskType);
        var found = !Directory.Exists(folder) ? needed.Select(n => new FoundMedia(n.Name, n.FriendlyName, null, "", "", "")).ToList()
            : choices.KickstartVersion == "3.9" ? InstallMediaFinder.FindCdMedia(sheet, needed, choices.KickstartVersion, folder)
            : InstallMediaFinder.FindAdfs(sheet, needed, folder);
        return (needed, found);
    }

    /// <summary>The version and file choices a settings file holds, as an install uses them.</summary>
    public static FileChoices Choices(SettingsFile file, InputDataSheet sheet) => new(
        Version(sheet, file.Get("KickstartVersiontoUse") ?? ""),
        file.Languages.Prepend("English").Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
        file.Get("SelectedIconSet") ?? "");

    /// <summary>A blank folder in a settings file means the imager's own one.</summary>
    public static string Chosen(string? folder, string usual) => string.IsNullOrWhiteSpace(folder) ? usual : folder;

    // The table's spelling of the version: files saved by the current imager may say "3.2.3.0".
    private static string Version(InputDataSheet sheet, string saved)
    {
        foreach (var row in sheet["OSVersionstoInstall"])
            if (Same(row["KickstartVersion"], saved))
                return row["KickstartVersion"];
        return saved;
    }

    private static bool Same(string a, string b) =>
        System.Version.TryParse(a, out var va) && System.Version.TryParse(b, out var vb)
            ? va.Major == vb.Major && va.Minor == vb.Minor && Math.Max(va.Build, 0) == Math.Max(vb.Build, 0)
              && Math.Max(va.Revision, 0) == Math.Max(vb.Revision, 0)
            : string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
