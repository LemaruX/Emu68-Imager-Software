// Step 5: a summary of every choice, then Write. Write checks the choices as the current imager does
// when Run is pressed (the folders are searched then), lists anything to put right, and otherwise
// downloads, prepares and writes the image file, showing what it is doing.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.Downloads;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Install;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.ViewModels;

public record SummaryItem(string Label, string Value);

// A problem found while checking, with the step where it can be fixed (0-based index).
public record Problem(string Message, int StepIndex, string StepName);

/// <summary>The pages' choices: a settings file, and what the pages hold that settings files don't.</summary>
public sealed record PageChoices(SettingsFile Settings, IReadOnlyList<Core.Display.P96Resolution> P96Resolutions,
    string UnicamDeviceType);

public partial class ReviewViewModel : StepViewModel
{
    private const int MostLogLines = 500;

    private readonly Action<int> _goToStep;
    private readonly DiskLayoutViewModel _disk;
    private readonly AppPreferences _preferences;
    private readonly AppFolders _folders;
    private readonly Func<PageChoices> _choices;
    private readonly Func<int, string> _stepName;
    private CancellationTokenSource? _stop;

    // The disk or image is chosen on the Disk layout step, as the partition sizes depend on it.
    public ReviewViewModel(Action<int> goToStep, DiskLayoutViewModel disk, AppPreferences preferences, AppFolders folders,
        Func<PageChoices> choices, Func<int, string> stepName)
        : base(5, "Review & write", "Review and write", "Check everything, then write the disk or image file.")
    {
        _goToStep = goToStep;
        _disk = disk;
        _preferences = preferences;
        _folders = folders;
        _choices = choices;
        _stepName = stepName;
    }

    public ObservableCollection<SummaryItem> Summary { get; } = [];

    public ObservableCollection<Problem> Problems { get; } = [];

    public bool HasProblems => Problems.Count > 0;

    [RelayCommand]
    private void FixProblem(Problem problem) => _goToStep(problem.StepIndex);

    public string TargetText => _disk.WriteToDisk
        ? _disk.SelectedDisk is { } d ? $"{d.FriendlyName} — everything on it will be erased." : "No disk chosen."
        : $"Image file {_disk.ImagePath} ({_disk.ImageSizeText})";

    [RelayCommand]
    private void ChangeTarget() => _goToStep(_disk.Number - 1);

    /// <summary>Fills the summary from the pages. Called when the step is shown.</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(TargetText));
        Summary.Clear();
        var f = _choices().Settings;
        bool installOs = f.GetBool("InstallOSFiles") ?? true;
        Summary.Add(new("Workbench", Join(f.Get("KickstartVersiontoUseFriendlyName"), $"Emu68 {f.Get("Emu68VersionType")}",
            installOs ? "Workbench installed" : "Emu68 boot files only")));
        if (installOs)
        {
            var ticked = f.Packages.Rows.Count(r => SettingsFile.ParseBool(r["PackageNameUserSelected"]) == true
                                                    && SettingsFile.ParseBool(r["PackageinScope"]) != false);
            Summary.Add(new("Software", Join(f.Get("SelectedIconSet"), Named("MUI", f.Get("MUIVersion")), Named("AHI", f.Get("AHIVersion")),
                Or(f.Get("NetworkStack"), "No network"), $"{ticked} packages ticked")));
            Summary.Add(new("Display", Join(f.Get("ScreenModetoUseFriendlyName"), f.Get("ScreenModetoUseWB"),
                f.GetInt("ScreenModeWBColourDepth") is { } bits ? $"{bits}-bit" : "",
                f.GetBool("WorkbenchBackDropEnabled") == true ? "Backdrop on" : "")));
        }
        else
            Summary.Add(new("Display", f.Get("ScreenModetoUseFriendlyName") ?? ""));
        if (_disk.Layout is { } layout)
            Summary.Add(new("Disk", Join([layout.Type == DiskType.Gpt ? "GPT" : "MBR",
                .. layout.Area.Partitions.Select(p => $"{(p.Kind == PartitionKind.AmigaHost ? "Amiga" : p.VolumeName)} {ByteSize.Format(p.SizeBytes)}")])));
        Summary.Add(new("Kickstart folder", InstallSetup.Chosen(f.Get("ROMLocation"), _folders.Kickstarts)));
        if (installOs)
            Summary.Add(new("Install media folder", InstallSetup.Chosen(f.Get("InstallMediaLocation"), _folders.InstallMedia)));
    }

    private static string Named(string what, string? version) => string.IsNullOrEmpty(version) ? "" : $"{what} {version}";
    private static string Or(string? text, string otherwise) => string.IsNullOrEmpty(text) ? otherwise : text;
    private static string Join(params string?[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));

    [ObservableProperty]
    private string _writeStatus = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanWrite))]
    [NotifyCanExecuteChangedFor(nameof(WriteCommand), nameof(StopCommand))]
    private bool _isWriting;

    public bool CanWrite => !IsWriting;

    /// <summary>What the write is doing, newest last.</summary>
    public ObservableCollection<string> Log { get; } = [];

    [ObservableProperty]
    private bool _hasLog;

    // Setting: RunParallel. On for a new set-up, as in the current imager.
    [ObservableProperty]
    private bool _downloadInParallel = true;

    public IReadOnlyList<int> AtOnceChoices { get; } =
        Enumerable.Range(Downloader.FewestAtOnce, Downloader.MostAtOnce - Downloader.FewestAtOnce + 1).ToList();

    /// <summary>How many at once when downloading in parallel; remembered on this computer.</summary>
    public int DownloadsAtOnce
    {
        get => _preferences.DownloadsAtOnce;
        set
        {
            _preferences.DownloadsAtOnce = value;
            OnPropertyChanged();
        }
    }

    public override void LoadSettings(SettingsFile file, ICollection<string> warnings) =>
        DownloadInParallel = file.GetBool("RunParallel") ?? DownloadInParallel;

    public override void SaveSettings(SettingsFile file) => file.SetBool("RunParallel", DownloadInParallel);

    private void AddProblem(string message, InstallPage page)
    {
        var index = page switch
        {
            InstallPage.AmigaOs => 0,
            InstallPage.Software => 1,
            InstallPage.Display => 2,
            _ => 3,
        };
        Problems.Add(new Problem(message, index, _stepName(index)));
        OnPropertyChanged(nameof(HasProblems));
    }

    private void ClearProblems()
    {
        Problems.Clear();
        OnPropertyChanged(nameof(HasProblems));
    }

    // Lines come from the download and write threads.
    private void AddLog(string line) => Dispatcher.UIThread.Post(() =>
    {
        Log.Add(line);
        while (Log.Count > MostLogLines)
            Log.RemoveAt(0);
        HasLog = true;
    });

    private void SetStatus(string text) => Dispatcher.UIThread.Post(() => WriteStatus = text);

    [RelayCommand(CanExecute = nameof(IsWriting))]
    private void Stop() => _stop?.Cancel();

    /// <summary>The checks that need no searching. Returns false if there are problems.</summary>
    private bool CheckTarget(SettingsFile file)
    {
        if (_disk.Layout is null)
            AddProblem("No disk has been set up.", InstallPage.Disk);
        else if (_disk.WriteToDisk)
            AddProblem("Writing straight to a disk isn't ready yet. Choose an image file for now.", InstallPage.Disk);
        else if (string.IsNullOrWhiteSpace(_disk.ImagePath))
            AddProblem("Choose where to save the image file.", InstallPage.Disk);
        if (file.GetBool("CreateCustomKickstart") == true)
            AddProblem("Adding USB to the Kickstart isn't ready yet. Untick it for now.", InstallPage.Software);
        return !HasProblems;
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private async Task Write()
    {
        ClearProblems();
        Log.Clear();
        HasLog = false;
        WriteStatus = "";
        var page = _choices();
        if (!CheckTarget(page.Settings))
            return;

        IsWriting = true;
        using var stop = _stop = new CancellationTokenSource();
        var cancel = stop.Token;
        var imagePath = _disk.ImagePath;
        try
        {
            using var client = new HttpClient();
            WriteStatus = "Getting the imager's data…";
            var sheet = await InputDataStore.ForInstallAsync(client, _folders.InputDataFile, cancel);
            if (sheet is null)
            {
                WriteStatus = "The imager's data couldn't be downloaded. Check the internet connection and try again.";
                return;
            }

            WriteStatus = "Looking for your Kickstart ROMs and install media…";
            var request = await Task.Run(() => InstallSetup.FromSettings(page.Settings, sheet, _folders, page.P96Resolutions,
                page.UnicamDeviceType, ImagerVersion, DateTime.Now), cancel);
            foreach (var problem in InstallBuilder.Checks(request))
                AddProblem(problem.Message, problem.Page);
            if (HasProblems)
            {
                WriteStatus = "";
                return;
            }
            AddLog($"Kickstart: {request.Kickstarts.Main!.FriendlyName} ({request.Kickstarts.Main.Path})");
            foreach (var medium in request.Media)
                AddLog($"Install media: {medium.FriendlyName} ({medium.Path})");
            foreach (var (package, path) in request.UserFiles)
                AddLog($"Your files for {package}: {path}");

            var downloader = new Downloader(client, AminetMirror.From(sheet), AddLog);
            await InstallRunner.WriteImageAsync(request, imagePath, _folders, downloader,
                DownloadInParallel ? DownloadsAtOnce : 1, stage => SetStatus(stage + "…"), AddLog, cancel);
            SetStatus($"Finished. The image is {imagePath}");
        }
        catch (OperationCanceledException)
        {
            SetStatus("Stopped.");
        }
        catch (InstallFailedException e)
        {
            AddLog(e.Message);
            SetStatus("It couldn't be finished. The last lines below say why.");
        }
        // A file in use, a full disk or a bug: say so rather than closing the imager.
        catch (Exception e)
        {
            AddLog($"{e.GetType().Name}: {e.Message}");
            SetStatus("Something went wrong. The last lines below say what.");
        }
        finally
        {
            IsWriting = false;
            _stop = null;
        }
    }

    /// <summary>Written into config.txt and the scripts the imager changes, as the current imager writes its own.</summary>
    public static string ImagerVersion
    {
        get
        {
            var v = typeof(ReviewViewModel).Assembly.GetName().Version;
            return v is null ? "3.0" : $"{v.Major}.{v.Minor}";
        }
    }
}
