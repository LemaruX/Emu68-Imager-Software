// The main window: which step is showing, moving between steps, and the update banner.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Emu68Imager.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    public IReadOnlyList<StepViewModel> Steps { get; }

    public MainViewModel()
    {
        var disk = new DiskLayoutViewModel();
        Steps =
        [
            new AmigaOsViewModel(),
            new SoftwareViewModel(),
            new DisplayViewModel(),
            disk,
            new ReviewViewModel(index => CurrentStepIndex = index, disk),
        ];
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentStep), nameof(StepText), nameof(CanGoBack), nameof(NextText), nameof(CanGoNext))]
    private int _currentStepIndex;

    public StepViewModel CurrentStep => Steps[CurrentStepIndex];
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

    // Update banner. Dummy for now: later this checks GitHub for a newer release.
    [ObservableProperty]
    private bool _updateAvailable = true;
    public string UpdateText => "Emu68 Imager 3.0.1 is available.";

    [RelayCommand]
    private void DismissUpdate() => UpdateAvailable = false;

    public string VersionText => $"v3.0 preview · {OperatingSystemName}";

    // Dummy: later this is the date of the downloaded spreadsheet data.
    public string InputDataText => $"Input data: updated today, {DateTime.Now:HH:mm}";

    private static string OperatingSystemName =>
        OperatingSystem.IsWindows() ? "Windows" :
        OperatingSystem.IsMacOS() ? "macOS" :
        OperatingSystem.IsLinux() ? "Linux" : RuntimeInformation.OSDescription;
}
