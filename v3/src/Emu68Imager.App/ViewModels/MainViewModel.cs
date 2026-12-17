// The main window: which step is showing, moving between steps, loading and saving
// settings files, and the banners at the top.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    public IReadOnlyList<StepViewModel> Steps { get; }

    public AppFolders Folders { get; }

    public MainViewModel() : this(null)
    {
    }

    /// <param name="listDisks">Lists the disks that may be written to; tests give their own.</param>
    /// <param name="preferences">This computer's choices; without one, nothing is remembered.</param>
    /// <param name="folders">Where the imager's files go; nothing is created here.</param>
    public MainViewModel(Func<IReadOnlyList<TargetDisk>>? listDisks, AppPreferences? preferences = null,
        AppFolders? folders = null)
    {
        Folders = folders ?? new AppFolders(AppContext.BaseDirectory);
        var disk = new DiskLayoutViewModel(listDisks, Folders);
        var os = new AmigaOsViewModel(Folders);
        disk.Follow(os);
        var software = new SoftwareViewModel();
        software.Follow(os);
        var display = new DisplayViewModel();
        display.Follow(os);
        Steps =
        [
            os,
            software,
            display,
            disk,
            new ReviewViewModel(index => CurrentStepIndex = index, disk, preferences ?? new AppPreferences(), Folders,
                () => new PageChoices(CurrentSettings(), display.P96.Included, display.SelectedUnicamDevice.Value),
                index => Steps[index].NavTitle),
        ];

        // The start-up download can finish after the window is up. A weak link, so the many view
        // models the tests make aren't kept alive by the store.
        var self = new WeakReference<MainViewModel>(this);
        Action? refresh = null;
        refresh = () =>
        {
            if (self.TryGetTarget(out var vm))
                Dispatcher.UIThread.Post(() => vm.OnPropertyChanged(nameof(InputDataText)));
            else
                InputDataStore.LatestChanged -= refresh;
        };
        InputDataStore.LatestChanged += refresh;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentStep), nameof(StepText), nameof(CanGoBack), nameof(NextText), nameof(CanGoNext))]
    private int _currentStepIndex;

    public StepViewModel CurrentStep => Steps[CurrentStepIndex];

    partial void OnCurrentStepIndexChanged(int value)
    {
        if (Steps[value] is ReviewViewModel review)
            review.Refresh();
        // The Software and Disk pages decide some of the media needed (languages, icons, disk type).
        if (Steps[value] is AmigaOsViewModel os)
            os.RescanCommand.Execute(null);
    }

    /// <summary>Starts searching the Kickstart and install media folders. The app calls this; tests don't.</summary>
    public void StartSearching() =>
        Steps.OfType<AmigaOsViewModel>().Single().SearchWith(() => new FolderSearch(CurrentSettings(), Folders));

    /// <summary>Every page's choices in a new settings file, as Save would write them.</summary>
    public SettingsFile CurrentSettings()
    {
        var file = SettingsFile.CreateNew();
        foreach (var step in Steps)
            step.SaveSettings(file);
        return file;
    }
    public string StepText => $"Step {CurrentStepIndex + 1} of {Steps.Count}";
    public bool CanGoBack => CurrentStepIndex > 0;
    public bool CanGoNext => CurrentStepIndex < Steps.Count - 1;
    // The last step has its own Write button, so Next is hidden there.
    public string NextText => CanGoNext ? $"Next: {Steps[CurrentStepIndex + 1].NavTitle}" : "";

    [RelayCommand]
    private void Next()
    {
        if (CanGoNext) CurrentStepIndex++;
    }

    [RelayCommand]
    private void Back()
    {
        if (CanGoBack) CurrentStepIndex--;
    }

    // ---- Settings files ----

    // The last file loaded, or a new one. Saving writes the pages' settings into it, so
    // everything in a loaded file that v3 doesn't show yet is saved back unchanged.
    private SettingsFile _settingsFile = SettingsFile.CreateNew();

    /// <summary>Loads a settings file into every step. Returns false, and says why in the notice, if it can't.</summary>
    public bool LoadSettings(string path)
    {
        SettingsFile file;
        try
        {
            file = SettingsFileFormat.Load(path);
        }
        catch (Exception e) when (e is SettingsFileException or IOException or UnauthorizedAccessException)
        {
            ShowNotice($"Couldn't load {Path.GetFileName(path)}: {e.Message}", isError: true);
            return false;
        }

        var warnings = new List<string>();
        if (file.IsNewerThanFormat)
            warnings.Add($"It was saved by a newer imager (version {file.Version}), so some settings may not show.");
        foreach (var step in Steps)
            step.LoadSettings(file, warnings);
        _settingsFile = file;

        ShowNotice(string.Join(" ", [$"Loaded the settings from {Path.GetFileName(path)}.", .. warnings]),
            isError: false);
        return true;
    }

    /// <summary>Saves every step's settings to a file. Returns false, and says why in the notice, if it can't.</summary>
    public bool SaveSettings(string path)
    {
        foreach (var step in Steps)
            step.SaveSettings(_settingsFile);
        try
        {
            SettingsFileFormat.Save(_settingsFile, path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowNotice($"Couldn't save {Path.GetFileName(path)}: {e.Message}", isError: true);
            return false;
        }
        ShowNotice($"Saved the settings to {Path.GetFileName(path)}.", isError: false);
        return true;
    }

    // Notice banner: the result of loading or saving.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    private string? _notice;

    [ObservableProperty]
    private bool _noticeIsError;

    public bool HasNotice => Notice is not null;

    private void ShowNotice(string text, bool isError)
    {
        NoticeIsError = isError;
        Notice = text;
    }

    [RelayCommand]
    private void DismissNotice() => Notice = null;

    // Update banner. Hidden until v3 checks GitHub for a newer release; the layout test shows it.
    [ObservableProperty]
    private bool _updateAvailable;
    public string UpdateText => "Emu68 Imager 3.0.1 is available.";

    [RelayCommand]
    private void DismissUpdate() => UpdateAvailable = false;

    public string VersionText => $"v3.0 preview · {OperatingSystemName}";

    /// <summary>Where the data an install uses came from: the built-in copy, or the date it was downloaded.</summary>
    public string InputDataText => $"Input data: {InputDataStore.LatestSource}";

    private static string OperatingSystemName =>
        OperatingSystem.IsWindows() ? "Windows" :
        OperatingSystem.IsMacOS() ? "macOS" :
        OperatingSystem.IsLinux() ? "Linux" : RuntimeInformation.OSDescription;
}
