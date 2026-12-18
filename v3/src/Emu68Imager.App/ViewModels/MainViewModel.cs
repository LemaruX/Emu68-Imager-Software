// The main window: which step is showing, moving between steps, loading and saving
// settings files, and the banners at the top.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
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

    /// <summary>This computer's choices (the Options window).</summary>
    public AppPreferences Preferences { get; }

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
        Preferences = preferences ?? new AppPreferences();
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
            new ReviewViewModel(index => CurrentStepIndex = index, disk, Preferences, Folders,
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

    // Update banner. Shown when the project has a newer release than this one (CheckForUpdateAsync).
    [ObservableProperty]
    private bool _updateAvailable;

    [ObservableProperty]
    private string _updateText = "";

    /// <summary>The newer release's page, opened by "Download update".</summary>
    public string? UpdateUrl { get; private set; }

    /// <summary>This imager's version, as GitHub's releases are numbered ("3.0.0").</summary>
    public static Version CurrentVersion =>
        typeof(MainViewModel).Assembly.GetName().Version is { } v ? new Version(v.Major, v.Minor, Math.Max(v.Build, 0)) : new Version(3, 0, 0);

    /// <summary>Shows the banner for a newer release, or nothing for null.</summary>
    public void ShowUpdate(UpdateInfo? update)
    {
        if (update is null)
            return;
        UpdateUrl = update.PageUrl;
        UpdateText = $"Emu68 Imager {update.Version} is available.";
        UpdateAvailable = true;
    }

    /// <summary>Looks for a newer release at start-up. Quiet when there isn't one or GitHub can't be reached.</summary>
    public async Task CheckForUpdateAsync()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        var update = await UpdateChecker.CheckAsync(client, CurrentVersion);
        Dispatcher.UIThread.Post(() => ShowUpdate(update));
    }

    /// <summary>The Options window's "Check for updates": shows the banner for a newer release and says what it found.</summary>
    public async Task<string> CheckForUpdateNowAsync()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        var (reached, update) = await UpdateChecker.CheckWithStatusAsync(client, CurrentVersion);
        if (!reached)
            return "Couldn't check. GitHub couldn't be reached; check the internet connection and try again.";
        ShowUpdate(update);
        return update is null ? "You have the newest version." : $"Version {update.Version} is available. See the banner at the top.";
    }

    /// <summary>The Options window's "Update input data now": downloads the sheet again and says what happened.</summary>
    public async Task<string> UpdateInputDataNowAsync()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var sheet = await InputDataStore.DownloadAsync(client, Folders.InputDataFile);
        if (sheet is null)
            return "Couldn't update. The data couldn't be downloaded; check the internet connection and try again.";
        return "Updated. A write uses the newest data straight away; the pages pick it up the next time the imager starts.";
    }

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
