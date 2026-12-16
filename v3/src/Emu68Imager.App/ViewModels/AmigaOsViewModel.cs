// Step 1: Workbench version, Emu68 version, and the Kickstart and install media folders.
// Uses dummy data for now; later the choices come from the spreadsheet data and the folder
// checks really scan the folders.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.ViewModels;

/// <param name="Version">Saved as KickstartVersiontoUse, e.g. "3.2.3".</param>
/// <param name="FriendlyName">Saved as KickstartVersiontoUseFriendlyName.</param>
/// <param name="InstallMediaType">Saved as OSInstallMediaType.</param>
public record OsChoice(string Version, string Name, string Description, string FriendlyName, string InstallMediaType);

public record InstallDisk(string Disk, bool Found, string MatchedFile)
{
    public string Status => Found ? "Found" : "Missing";
}

public partial class AmigaOsViewModel : StepViewModel
{
    public AmigaOsViewModel() : base(1, "Amiga OS", "Choose your Amiga OS",
        "Pick the Workbench version and point the imager at your Kickstart ROM and install media. " +
        "Files are matched by checksum, so names don't matter.")
    {
        SelectedOs = OsChoices[1];
        _selectedEmu68Version = Emu68Versions[0];
    }

    // Settings: KickstartVersiontoUse, KickstartVersiontoUseFriendlyName, OSInstallMediaType.
    // Placeholder values until the OS list comes from the input data.
    public ObservableCollection<OsChoice> OsChoices { get; } =
    [
        new("3.1", "OS 3.1", "From ADFs. Classic and light.", "Workbench 3.1", "ADF"),
        new("3.2.3", "OS 3.2.3", "Recommended. From ADFs.", "Workbench 3.2.3", "ADF"),
        new("3.9", "OS 3.9", "From the CD ISO.", "Workbench 3.9", "CD"),
    ];

    [ObservableProperty]
    private OsChoice? _selectedOs;

    // Setting: Emu68VersionType. Placeholder values until the list comes from the input data.
    public ObservableCollection<Choice> Emu68Versions { get; } =
    [
        new("Release", "Release 1.0.6 (stable)"),
        new("Nightly", "Nightly"),
    ];

    [ObservableProperty]
    private Choice _selectedEmu68Version;

    // Setting: InstallOSFiles
    [ObservableProperty]
    private bool _installOsFiles = true;

    // Settings: ROMLocation, InstallMediaLocation
    [ObservableProperty]
    private string _kickstartFolder = "~/Amiga/Kickstarts";

    [ObservableProperty]
    private string _installMediaFolder = "~/Amiga/OS32";

    public string KickstartStatus => "Found Kickstart 3.2.3 (47.115) for A1200 · 3 WHDLoad ROMs";

    public IReadOnlyList<InstallDisk> InstallDisks { get; } =
    [
        new("Install3.2", true, "Install3.2.adf"),
        new("Workbench3.2", true, "wb32.adf"),
        new("Extras3.2", true, "Extras3.2.adf"),
        new("Classes3.2", false, "Add it to the folder and press Rescan"),
    ];

    [RelayCommand]
    private void Rescan()
    {
        // Later: scan the folders again.
    }

    public override void LoadSettings(SettingsFile file, ICollection<string> warnings)
    {
        var version = file.Get("KickstartVersiontoUse");
        if (!string.IsNullOrEmpty(version))
        {
            var os = OsChoices.FirstOrDefault(o => SameVersion(o.Version, version));
            if (os is null)
            {
                var friendly = file.Get("KickstartVersiontoUseFriendlyName") ?? "";
                os = new OsChoice(version, string.IsNullOrEmpty(friendly) ? $"OS {version}" : friendly,
                    "From the settings file.", friendly, file.Get("OSInstallMediaType") ?? "");
                OsChoices.Add(os);
            }
            SelectedOs = os;
        }

        SelectedEmu68Version = Choice.Pick(Emu68Versions, file.Get("Emu68VersionType"), SelectedEmu68Version);
        InstallOsFiles = file.GetBool("InstallOSFiles") ?? InstallOsFiles;
        KickstartFolder = TextOr(file, "ROMLocation", KickstartFolder);
        InstallMediaFolder = TextOr(file, "InstallMediaLocation", InstallMediaFolder);
    }

    public override void SaveSettings(SettingsFile file)
    {
        file.Set("KickstartVersiontoUse", SelectedOs?.Version);
        file.Set("KickstartVersiontoUseFriendlyName", SelectedOs?.FriendlyName);
        file.Set("OSInstallMediaType", SelectedOs?.InstallMediaType);
        file.Set("Emu68VersionType", SelectedEmu68Version.Value);
        file.SetBool("InstallOSFiles", InstallOsFiles);
        file.Set("ROMLocation", KickstartFolder);
        file.Set("InstallMediaLocation", InstallMediaFolder);
    }

    // The current imager saves the version as a System.Version, so "3.2.3" and "3.2.3.0" are the same.
    private static bool SameVersion(string a, string b) =>
        Version.TryParse(a, out var va) && Version.TryParse(b, out var vb)
            ? va.Major == vb.Major && va.Minor == vb.Minor && Math.Max(va.Build, 0) == Math.Max(vb.Build, 0)
              && Math.Max(va.Revision, 0) == Math.Max(vb.Revision, 0)
            : string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
