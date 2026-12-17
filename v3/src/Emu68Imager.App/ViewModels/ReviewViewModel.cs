// Step 5: summary of every choice, problems to fix, and where to write.
// Dummy data for now; later the summary is built from the other steps' settings and the
// problems come from checking them.
using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Emu68Imager.Core.Downloads;
using Emu68Imager.Core.Settings;
using System.Linq;

namespace Emu68Imager.App.ViewModels;

public record SummaryItem(string Label, string Value);

// A problem found while checking, with the step where it can be fixed (0-based index).
public record Problem(string Message, int StepIndex, string StepName);

public partial class ReviewViewModel : StepViewModel
{
    private readonly Action<int> _goToStep;
    private readonly DiskLayoutViewModel _disk;
    private readonly AppPreferences _preferences;

    // The disk or image is chosen on the Disk layout step, as the partition sizes depend on it.
    public ReviewViewModel(Action<int> goToStep, DiskLayoutViewModel disk, AppPreferences preferences) : base(5, "Review & write", "Review and write",
        "Check everything, then write the disk or image file.")
    {
        _goToStep = goToStep;
        _disk = disk;
        _preferences = preferences;
    }

    public IReadOnlyList<SummaryItem> Summary { get; } =
    [
        new("Workbench", "OS 3.2.3 · Emu68 Release 1.0.6 · Workbench installed"),
        new("Software", "GlowIcons · AHI 6.x · MUI 5.0 · Roadshow · Poseidon 4.5 · 4 packages"),
        new("Display", "1920x1080 @ 60Hz · RTG 1280x720, 16-bit · Backdrop on"),
        new("Disk", "MBR · FAT32 512 MB · Amiga (ID 76) 7.2 GB"),
    ];

    public IReadOnlyList<Problem> Problems { get; } =
    [
        new("Install disk Classes3.2 was not found.", 0, "Amiga OS"),
    ];

    public bool HasProblems => Problems.Count > 0;

    [RelayCommand]
    private void FixProblem(Problem problem) => _goToStep(problem.StepIndex);

    public string TargetText => _disk.WriteToDisk
        ? _disk.SelectedDisk is { } d ? $"{d.FriendlyName} — everything on it will be erased." : "No disk chosen."
        : $"Image file {_disk.ImagePath} ({_disk.ImageSizeText})";

    [RelayCommand]
    private void ChangeTarget() => _goToStep(_disk.Number - 1);

    [ObservableProperty]
    private string _writeStatus = "";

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

    [RelayCommand]
    private void Write()
    {
        WriteStatus = "Preview only: nothing is written yet.";
    }
}
