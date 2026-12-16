// Step 1: Workbench version, Emu68 version, and the Kickstart and install media folders.
// Uses dummy data for now; later the choices come from the spreadsheet data and the folder
// checks really scan the folders.
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Emu68Imager.App.ViewModels;

public record OsChoice(string Name, string Description);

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
    }

    // Setting: KickstartVersiontoUse
    public IReadOnlyList<OsChoice> OsChoices { get; } =
    [
        new("OS 3.1", "From ADFs. Classic and light."),
        new("OS 3.2.3", "Recommended. From ADFs."),
        new("OS 3.9", "From the CD ISO."),
    ];

    [ObservableProperty]
    private OsChoice? _selectedOs;

    // Setting: Emu68VersionType
    public IReadOnlyList<string> Emu68Versions { get; } = ["Release 1.0.6 (stable)", "Nightly"];

    [ObservableProperty]
    private string _selectedEmu68Version = "Release 1.0.6 (stable)";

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
}
