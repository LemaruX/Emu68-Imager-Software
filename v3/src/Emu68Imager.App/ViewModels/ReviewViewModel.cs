// Step 5: summary of every choice, problems to fix, and where to write.
// Dummy data for now; later the summary is built from the other steps' settings and the
// problems come from checking them.
using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Emu68Imager.App.ViewModels;

public record SummaryItem(string Label, string Value);

// A problem found while checking, with the step where it can be fixed (0-based index).
public record Problem(string Message, int StepIndex, string StepName);

public partial class ReviewViewModel : StepViewModel
{
    private readonly Action<int> _goToStep;

    public ReviewViewModel(Action<int> goToStep) : base(5, "Review & write", "Review and write",
        "Check everything, choose a disk or an image file, and write it.")
    {
        _goToStep = goToStep;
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

    // Settings: OutputType, OutputPath
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WriteToImage))]
    private bool _writeToDisk = true;

    public bool WriteToImage => !WriteToDisk;

    public IReadOnlyList<string> Disks { get; } =
        ["Disk 2 · SD Card · 16 GB (removable)", "Disk 3 · USB Drive · 64 GB (removable)"];

    [ObservableProperty]
    private string _selectedDisk = "Disk 2 · SD Card · 16 GB (removable)";

    [ObservableProperty]
    private string _imagePath = "~/Emu68/Emu68Imager.img";

    [ObservableProperty]
    private string _writeStatus = "";

    [RelayCommand]
    private void Write()
    {
        WriteStatus = "Preview only: nothing is written yet.";
    }
}
