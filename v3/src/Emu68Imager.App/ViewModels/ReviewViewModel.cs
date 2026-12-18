// Step 5: a summary of every choice, then Write. Write checks the choices as the current imager does
// when Run is pressed (the folders are searched then), lists anything to put right, and otherwise
// downloads, prepares and writes the image file or the disk, showing what it is doing. A disk is
// only written after the user agrees to it being erased, and with administrator rights: if the
// imager doesn't have them, a copy of it is started with them for the writing alone.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.Disk.Writing;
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
        DiskJobRunner = DefaultDiskJobRunner;
    }

    /// <summary>Set by the page. Without it a disk isn't written, as nobody can agree to it being erased.</summary>
    public IUserDialogs? Dialogs { get; set; }

    /// <summary>The disks the imager may write to now; checked again before writing.</summary>
    public Func<IReadOnlyList<TargetDisk>> ListDisks { get; set; } = TargetDisks.List;

    /// <summary>
    /// Runs the disk steps: here when the imager has administrator rights, otherwise in a copy of
    /// the imager started with them. Null when neither can be done.
    /// </summary>
    public Func<DiskJobRunner?> DiskJobRunner { get; set; }

    private DiskJobRunner? DefaultDiskJobRunner() =>
        Environment.IsPrivilegedProcess ? DiskJob.RunHere
        : Environment.ProcessPath is { } exe ? ElevatedDiskJob.Runner(exe, System.IO.Path.Combine(_folders.Temp, "DiskJob"),
            _preferences.DetailedLog ? _runLog?.DetailedPath : null)
        : null;

    public ObservableCollection<SummaryItem> Summary { get; } = [];

    public ObservableCollection<Problem> Problems { get; } = [];

    public bool HasProblems => Problems.Count > 0;

    /// <summary>Things to know before writing, as the current imager's Run window lists them. Advice only.</summary>
    public ObservableCollection<string> Notes { get; } = [];

    public bool HasNotes => Notes.Count > 0;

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
        Notes.Clear();
        foreach (var note in PreRunInfo.Notes(InputDataStore.Current, f))
            Notes.Add(note);
        OnPropertyChanged(nameof(HasNotes));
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
        // The Picasso96 check needs the complete input data. Normally it is there already; if not, fetch it.
        var waiting = InputDataStore.Full is null;
        foreach (var (label, value) in PreRunInfo.Details(InputDataStore.Current, InputDataStore.Full, f, _folders.ExistingApplications,
                     _sheetFailed ? "can't be checked without an internet connection" : "being checked…"))
            Summary.Add(new(label, value));
        if (waiting && FetchSheet is not null && !_sheetFailed && !_fetchingSheet)
            _ = FetchSheetAsync();
    }

    /// <summary>Set by the page: gets the complete input data when it isn't there yet. Without it nothing is fetched.</summary>
    public Func<Task<InputDataSheet?>>? FetchSheet { get; set; }

    private bool _fetchingSheet, _sheetFailed;

    private async Task FetchSheetAsync()
    {
        _fetchingSheet = true;
        try
        {
            _sheetFailed = await FetchSheet!() is null;
        }
        catch (Exception) { _sheetFailed = true; }
        finally { _fetchingSheet = false; }
        await Dispatcher.UIThread.InvokeAsync(Refresh);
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

    // Setting: DeleteAllDownloadedFiles. Off for a new set-up, as in the current imager.
    [ObservableProperty]
    private bool _deleteDownloads;

    public override void LoadSettings(SettingsFile file, ICollection<string> warnings)
    {
        DownloadInParallel = file.GetBool("RunParallel") ?? DownloadInParallel;
        DeleteDownloads = file.GetBool("DeleteAllDownloadedFiles") ?? DeleteDownloads;
    }

    public override void SaveSettings(SettingsFile file)
    {
        file.SetBool("RunParallel", DownloadInParallel);
        file.SetBool("DeleteAllDownloadedFiles", DeleteDownloads);
    }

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
    private void AddLog(string line)
    {
        _runLog?.Add(line);
        Dispatcher.UIThread.Post(() => ShowLogLine(line));
    }

    private void ShowLogLine(string line)
    {
        // The disk writer numbers its steps: "(#12/#15) - Running command ...".
        if (DiskStepLine.Match(line) is { Success: true } m)
        {
            _stepText = $"step {m.Groups[1].Value} of {m.Groups[2].Value}";
            ShowProgress();
        }
        Log.Add(line);
        while (Log.Count > MostLogLines)
            Log.RemoveAt(0);
        HasLog = true;
    }

    private void SetStatus(string text)
    {
        _runLog?.Add(text);
        Dispatcher.UIThread.Post(() => WriteStatus = text);
    }

    // The file the lines are also written to, while writing.
    private RunLog? _runLog;

    // ---- Progress while writing: a moving bar, the stage, the disk step and the time so far ----

    /// <summary>The stages, in order: the sheet, the search, then InstallRunner's four.</summary>
    public const int StageCount = 6;

    private static readonly System.Text.RegularExpressions.Regex DiskStepLine = new(@"^\(#(\d+)/#(\d+)\)");
    private int _stage;
    private string _stepText = "";
    private DateTime _started;
    private DispatcherTimer? _clock;

    /// <summary>"Stage 3 of 6 · step 12 of 15 · 0:42 so far".</summary>
    [ObservableProperty]
    private string _progressText = "";

    private void StartStage(string name)
    {
        _stage = Math.Min(_stage + 1, StageCount);
        _stepText = "";
        WriteStatus = name + "…";
        ShowProgress();
    }

    // InstallRunner reports its stages from other threads.
    private void NextStage(string name) => Dispatcher.UIThread.Post(() => StartStage(name));

    private void ShowProgress()
    {
        var time = DateTime.Now - _started;
        ProgressText = string.Join(" · ", new[]
        {
            $"Stage {_stage} of {StageCount}", _stepText,
            $"{(int)time.TotalMinutes}:{time.Seconds:00} so far",
        }.Where(t => t.Length > 0));
    }

    partial void OnIsWritingChanged(bool value)
    {
        if (value)
        {
            _stage = 0;
            _stepText = "";
            _started = DateTime.Now;
            ShowProgress();
            _clock ??= new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => ShowProgress());
            _clock.Start();
        }
        else
            _clock?.Stop();
    }

    [RelayCommand(CanExecute = nameof(IsWriting))]
    private void Stop() => _stop?.Cancel();

    /// <summary>The checks that need no searching. Returns false if there are problems.</summary>
    private bool CheckTarget(SettingsFile file)
    {
        if (_disk.Layout is null)
            AddProblem("No disk has been set up.", InstallPage.Disk);
        else if (_disk.WriteToDisk)
        {
            if (_disk.SelectedDisk is null)
                AddProblem("Choose the SD card or USB disk to write to.", InstallPage.Disk);
        }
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
        _runLog = RunLog.Start(_folders.Logs, ImagerVersion, DateTime.Now);
        // Options: remove the older logs, and keep what the disk-writing library says in a second file.
        if (_preferences.KeepNewestLogs)
            LogCleanup.Trim(_folders.Logs, _preferences.LogsToKeep);
        using var detailedLog = _preferences.DetailedLog && _runLog is { } started ? HstLogging.WriteTo(started.DetailedPath) : null;
        using var stop = _stop = new CancellationTokenSource();
        var cancel = stop.Token;
        var imagePath = _disk.ImagePath;
        var disk = _disk.WriteToDisk ? _disk.SelectedDisk : null;
        // Once writing has started, a pop-up says how it ended, as it can take a while.
        (string Title, string Text)? ending = null;
        try
        {
            using var client = new HttpClient();
            StartStage("Getting the imager's data");
            var sheet = await InputDataStore.ForInstallAsync(client, _folders.InputDataFile, cancel);
            if (sheet is null)
            {
                SetStatus("The imager's data couldn't be downloaded. Check the internet connection and try again.");
                return;
            }

            StartStage("Looking for your Kickstart ROMs and install media");
            var request = await Task.Run(() => InstallSetup.FromSettings(page.Settings, sheet, _folders, page.P96Resolutions,
                page.UnicamDeviceType, ImagerVersion, DateTime.Now), cancel);
            foreach (var problem in InstallBuilder.Checks(request))
                AddProblem(problem.Message, problem.Page);
            if (HasProblems)
            {
                foreach (var problem in Problems)
                    _runLog?.Add($"Problem: {problem.Message}");
                WriteStatus = "";
                return;
            }
            DiskJobRunner? runJob = null;
            if (disk is not null)
            {
                runJob = DiskJobRunner();
                if (runJob is null)
                {
                    SetStatus("The imager can't get administrator rights to write to the disk. Start it as administrator and try again.");
                    return;
                }
                WriteStatus = "";
                if (Dialogs is null || !await Dialogs.ConfirmAsync("Erase the disk?",
                        $"Everything on {disk.FriendlyName} ({disk.OutputPath}) will be erased. If this isn't the disk " +
                        "you want to set up, choose Cancel." +
                        (Environment.IsPrivilegedProcess ? "" : " The imager will ask for administrator rights to write to it.")))
                {
                    SetStatus("Nothing was written.");
                    return;
                }
            }

            ending = ("Stopped", "");   // replaced below by how it ended
            AddLog($"Kickstart: {request.Kickstarts.Main!.FriendlyName} ({request.Kickstarts.Main.Path})");
            foreach (var medium in request.Media)
                AddLog($"Install media: {medium.FriendlyName} ({medium.Path})");
            foreach (var (package, path) in request.UserFiles)
                AddLog($"Your files for {package}: {path}");

            // As the current imager does before it downloads (Remove-DownloadedFiles).
            if (DeleteDownloads)
            {
                AddLog($"Deleting existing files in {_folders.Downloads}");
                try
                {
                    await Task.Run(_folders.ClearDownloads, cancel);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    throw new InstallFailedException($"Unable to delete the downloaded files in {_folders.Downloads}: {e.Message}");
                }
            }

            var downloader = new Downloader(client, AminetMirror.From(sheet), AddLog);
            int atOnce = DownloadInParallel ? DownloadsAtOnce : 1;
            if (disk is not null)
            {
                await InstallRunner.WriteDiskAsync(request, disk, _folders, downloader, atOnce, NextStage,
                    AddLog, runJob!, ListDisks, cancel);
                SetStatus($"Finished. {disk.FriendlyName} is set up.");
                ending = ("Finished", $"{disk.FriendlyName} is set up. Eject it before you take it out.");
            }
            else
            {
                await InstallRunner.WriteImageAsync(request, imagePath, _folders, downloader, atOnce,
                    NextStage, AddLog, cancel);
                SetStatus($"Finished. The image is {imagePath}");
                ending = ("Finished", $"The image is ready: {imagePath}");
            }
        }
        catch (OperationCanceledException)
        {
            SetStatus("Stopped." + PartlyWritten(disk));
            if (ending is not null) ending = ("Stopped", ("Writing was stopped." + PartlyWritten(disk)).Trim());
        }
        catch (InstallFailedException e)
        {
            AddLog(e.Message);
            SetStatus("It couldn't be finished. The last lines below say why." + PartlyWritten(disk));
            if (ending is not null) ending = ("It couldn't be finished", e.Message + PartlyWritten(disk));
        }
        // A file in use, a full disk or a bug: say so rather than closing the imager.
        catch (Exception e)
        {
            AddLog($"{e.GetType().Name}: {e.Message}");
            SetStatus("Something went wrong. The last lines below say what." + PartlyWritten(disk));
            if (ending is not null) ending = ("Something went wrong", e.Message + PartlyWritten(disk));
        }
        finally
        {
            IsWriting = false;
            _stop = null;
            if (_runLog is { } runLog)
            {
                runLog.Add("");
                runLog.Add($"Log closed at: {DateTime.Now:HH:mm:ss}");
                runLog.Dispose();
                _runLog = null;
                AddLogPath(runLog.Path);
                if (_preferences.DetailedLog && System.IO.File.Exists(runLog.DetailedPath))
                    AddLogPath(runLog.DetailedPath, detailed: true);
            }
        }

        if (ending is { } end && Dialogs is not null)
            await Dialogs.TellAsync(end.Title, end.Text);
    }

    // Where the log is, as the current imager says at the end of a run. Only on screen: the log is closed.
    private void AddLogPath(string path, bool detailed = false) => Dispatcher.UIThread.Post(() =>
        ShowLogLine($"A {(detailed ? "detailed " : "")}log of this write was saved to {path}"));

    private static string PartlyWritten(TargetDisk? disk) => disk is null ? "" :
        " If writing to the disk had started, it is only partly set up: write it again before using it.";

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
