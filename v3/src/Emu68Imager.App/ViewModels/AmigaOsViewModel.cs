// Step 1: Workbench version, Emu68 version, and the Kickstart and install media folders.
// The Workbench and Emu68 versions come from the input data (OSVersionstoInstall and
// Emu68Versions); the folder checks are still dummy data until they really scan the folders.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Emu68Imager.Core.InputData;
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
    public AmigaOsViewModel(AppFolders? folders = null) : base(1, "Amiga OS", "Choose your Amiga OS",
        "Pick the Workbench version and point the imager at your Kickstart ROM and install media. " +
        "Files are matched by checksum, so names don't matter.")
    {
        _folders = folders ?? new AppFolders(AppContext.BaseDirectory);
        _kickstartFolder = _folders.Kickstarts;
        _installMediaFolder = _folders.InstallMedia;

        var sheet = InputDataStore.Current;
        foreach (var row in sheet["OSVersionstoInstall"])
        {
            var media = row["InstallMedia"];
            OsChoices.Add(new OsChoice(row["KickstartVersion"], $"OS {row["KickstartVersion"]}",
                media == "CD" ? "From the CD." : "From ADF disk images.", row["KickstartVersionFriendlyName"], media));
        }
        SelectedOs = OsChoices.FirstOrDefault(o => o.Version == "3.2.3") ?? OsChoices.LastOrDefault();

        foreach (var row in sheet["Emu68Versions"])
            Emu68Versions.Add(new Choice(row["Emu68VersionType"], row["Emu68VersionTypeFriendlyName"]));
        var defaultRow = sheet["Emu68Versions"].FirstOrDefault(r => r.GetBool("Default")) ?? sheet["Emu68Versions"].FirstOrDefault();
        _selectedEmu68Version = Emu68Versions.FirstOrDefault(c => c.Value == defaultRow?["Emu68VersionType"])
                                ?? Emu68Versions.FirstOrDefault() ?? new Choice("Release", "Release");
    }

    // Settings: KickstartVersiontoUse, KickstartVersiontoUseFriendlyName, OSInstallMediaType.
    public ObservableCollection<OsChoice> OsChoices { get; } = [];

    [ObservableProperty]
    private OsChoice? _selectedOs;

    // Setting: Emu68VersionType
    public ObservableCollection<Choice> Emu68Versions { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTestEmu68Version))]
    private Choice _selectedEmu68Version;

    // The current imager warns ("Alpha or Beta Emu68!") when the version chosen isn't the sheet's default.
    public bool IsTestEmu68Version =>
        InputDataStore.Current["Emu68Versions"].FirstOrDefault(r => r["Emu68VersionType"] == SelectedEmu68Version.Value)
            is { } row && !row.GetBool("Default");

    // Setting: InstallOSFiles
    [ObservableProperty]
    private bool _installOsFiles = true;

    // Settings: ROMLocation, InstallMediaLocation
    [ObservableProperty]
    private string _kickstartFolder;

    [ObservableProperty]
    private string _installMediaFolder;

    private readonly AppFolders _folders;

    /// <summary>Set by the page: the folder pickers.</summary>
    public IUserDialogs Dialogs { get; set; } = new NoDialogs();

    [RelayCommand]
    private async Task ChooseKickstartFolder()
    {
        if (await Dialogs.PickFolderAsync("Select path to Kickstart", _folders.Kickstarts) is { } path)
            KickstartFolder = path;
    }

    [RelayCommand]
    private async Task ChooseInstallMediaFolder()
    {
        if (await Dialogs.PickFolderAsync("Select path to installation files", _folders.InstallMedia) is { } path)
            InstallMediaFolder = path;
    }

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
        KickstartFolder = TextOr(file, "ROMLocation", _folders.Kickstarts);
        InstallMediaFolder = TextOr(file, "InstallMediaLocation", _folders.InstallMedia);
    }

    public override void SaveSettings(SettingsFile file)
    {
        file.Set("KickstartVersiontoUse", SelectedOs?.Version);
        file.Set("KickstartVersiontoUseFriendlyName", SelectedOs?.FriendlyName);
        file.Set("OSInstallMediaType", SelectedOs?.InstallMediaType);
        file.Set("Emu68VersionType", SelectedEmu68Version.Value);
        file.SetBool("InstallOSFiles", InstallOsFiles);
        file.Set("ROMLocation", ChosenOnly(KickstartFolder, _folders.Kickstarts));
        file.Set("InstallMediaLocation", ChosenOnly(InstallMediaFolder, _folders.InstallMedia));
    }

    // As the current imager: the usual folder is saved as nothing, so a settings file doesn't tie
    // itself to where this copy of the imager is.
    private static string ChosenOnly(string folder, string usual) => folder == usual ? "" : folder;

    // The current imager saves the version as a System.Version, so "3.2.3" and "3.2.3.0" are the same.
    private static bool SameVersion(string a, string b) =>
        Version.TryParse(a, out var va) && Version.TryParse(b, out var vb)
            ? va.Major == vb.Major && va.Minor == vb.Minor && Math.Max(va.Build, 0) == Math.Max(vb.Build, 0)
              && Math.Max(va.Revision, 0) == Math.Max(vb.Revision, 0)
            : string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
