// Step 1: Workbench version, Emu68 version, and the Kickstart and install media folders.
// The Workbench and Emu68 versions come from the input data (OSVersionstoInstall and
// Emu68Versions). The folders are searched as the current imager's Check buttons do, whenever
// they or the Workbench version change, and again when the page is shown.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Install;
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

/// <summary>What the folder searches are given: the pages' choices and the imager's folders.</summary>
public sealed record FolderSearch(SettingsFile Settings, AppFolders Folders);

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

    [ObservableProperty]
    private string _kickstartStatus = "";

    [ObservableProperty]
    private bool _kickstartFound;

    public ObservableCollection<InstallDisk> InstallDisks { get; } = [];

    /// <summary>Shown instead of the list when it can't be made, or while searching.</summary>
    [ObservableProperty]
    private string _mediaStatus = "";

    // Set by the main view model once the window is up. Until then nothing is searched, so tests
    // and the designer don't read the disk.
    private Func<FolderSearch>? _search;
    private CancellationTokenSource? _searching;

    /// <summary>Starts searching the folders, now and whenever they change.</summary>
    public void SearchWith(Func<FolderSearch> search)
    {
        _search = search;
        Rescan();
    }

    partial void OnKickstartFolderChanged(string value) => Rescan();
    partial void OnInstallMediaFolderChanged(string value) => Rescan();
    partial void OnSelectedOsChanged(OsChoice? value) => Rescan();
    partial void OnInstallOsFilesChanged(bool value) => Rescan();

    [RelayCommand]
    private void Rescan()
    {
        if (_search is null)
            return;
        _searching?.Cancel();
        var cancel = (_searching = new CancellationTokenSource()).Token;
        var search = _search();
        KickstartStatus = "Searching…";
        KickstartFound = false;
        MediaStatus = InstallOsFiles ? "Searching…" : "";
        _ = SearchAsync(search, cancel);
    }

    private async Task SearchAsync(FolderSearch search, CancellationToken cancel)
    {
        try
        {
            // A short wait, so typing a folder name doesn't search after every letter.
            await Task.Delay(400, cancel);
            var file = search.Settings;
            var sheet = InputDataStore.Full ?? InputDataStore.Current;
            var choices = InstallSetup.Choices(file, sheet);
            var roms = await Task.Run(() => InstallSetup.FindKickstarts(sheet, choices.KickstartVersion,
                InstallSetup.Chosen(file.Get("ROMLocation"), search.Folders.Kickstarts)), cancel);
            if (cancel.IsCancellationRequested)
                return;
            (KickstartStatus, KickstartFound) = Describe(roms, choices.KickstartVersion);

            InstallDisks.Clear();
            if (!(file.GetBool("InstallOSFiles") ?? true))
                return;
            if (!InputDataStore.HasFileTables(sheet))
            {
                MediaStatus = "The list of install media shows once the imager's data has downloaded. Press Rescan then.";
                return;
            }
            var (_, found) = await Task.Run(() => InstallSetup.FindMedia(sheet, choices, file.Get("DiskType") ?? "MBR",
                InstallSetup.Chosen(file.Get("InstallMediaLocation"), search.Folders.InstallMedia)), cancel);
            if (cancel.IsCancellationRequested)
                return;
            foreach (var m in found)
                InstallDisks.Add(new InstallDisk(m.FriendlyName.Length > 0 ? m.FriendlyName : m.Name, m.IsFound,
                    m.Path is { } path ? System.IO.Path.GetFileName(path) : "Add it to the folder and press Rescan"));
            MediaStatus = found.Count == 0 ? "No install media is needed." : "";
        }
        catch (OperationCanceledException)
        {
        }
        // A folder that can't be read: say so on the page.
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            KickstartStatus = $"The folders couldn't be searched: {e.Message}";
            MediaStatus = "";
        }
    }

    private static (string, bool) Describe(KickstartSearch roms, string version)
    {
        var whd = roms.Found.Count(r => r.WhdLoadName.Length > 0);
        var whdText = whd == 0 ? "" : $" · {whd} {(whd == 1 ? "ROM" : "ROMs")} for WHDLoad";
        var limit = roms.Limit switch
        {
            KickstartSearchLimit.TooManyFiles => "The folder has too many ROM-sized files to search.",
            KickstartSearchLimit.SubfoldersIgnored => " (Its subfolders weren't searched: they have too many files.)",
            _ => "",
        };
        if (roms.Limit == KickstartSearchLimit.TooManyFiles)
            return (limit, false);
        if (roms.Main is { } main)
            return ($"Found {main.FriendlyName}{whdText}{limit}", true);
        if (roms.Found.FirstOrDefault(r => r.ExcludeMessage.Length > 0) is { } refused)
            return ($"{refused.ExcludeMessage} {refused.Path}", false);
        return ($"No Kickstart ROM for Workbench {version} was found{whdText}.{limit}", false);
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
