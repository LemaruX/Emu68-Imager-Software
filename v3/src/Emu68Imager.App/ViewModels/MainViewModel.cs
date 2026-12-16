// The main window: which step is showing, moving between steps, and the update banner.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Emu68Imager.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    public IReadOnlyList<StepViewModel> Steps { get; } =
    [
        new AmigaOsViewModel(),
        new PlaceholderViewModel(2, "Software", "Choose your software",
            "Pick the packages, icon set, AHI and MUI versions, network and USB.",
            ["Packages, with install drive and path for each", "Icon set", "AHI version: None / 4.x / 6.x",
             "MUI version: 3.8 / 5.0", "Languages", "TCP/IP stack, Wi-Fi SSID and password",
             "USB stack: Poseidon 4.5 / Neptune 6.x", "Add USB drivers to the Kickstart ROM"]),
        new PlaceholderViewModel(3, "Display & Pi", "Display and Raspberry Pi settings",
            "Screen modes for the Pi and Workbench, Unicam, and the SD card and chipset options.",
            ["Raspberry Pi screen mode, or a custom resolution", "Workbench output: Native / RTG, screen mode, colours, backdrop",
             "P96 resolutions", "Unicam, with its settings", "SD card: low speed, overclock and speed",
             "Buptest on first boot, disable scsi.device", "Force Agnus type: NTSC / PAL", "Enable DMA, enable IRQ"]),
        new PlaceholderViewModel(4, "Disk layout", "Set up the disk",
            "Choose MBR or GPT and size the partitions. Drag the edges in the bar or type exact sizes in the table.",
            ["Disk type: MBR / GPT, Simple / Advanced", "Disk bar plus partition table, in sync",
             "FAT32 and Amiga (ID 76) partitions", "Amiga partitions inside each ID 76 partition",
             "Per partition: names, DosType, Mask, Buffers, MaxTransfer, Priority, Bootable, Mountable",
             "Import files into an Amiga partition"]),
        new PlaceholderViewModel(5, "Review & write", "Review and write",
            "Check everything, choose a disk or an image file, and write it.",
            ["Summary of every choice", "Problems found, with a link to the step to fix them",
             "Write to: SD card / disk, or image file", "Progress while writing"]),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentStep), nameof(StepText), nameof(CanGoBack), nameof(NextText), nameof(CanGoNext))]
    private int _currentStepIndex;

    public StepViewModel CurrentStep => Steps[CurrentStepIndex];
    public string StepText => $"Step {CurrentStepIndex + 1} of {Steps.Count}";
    public bool CanGoBack => CurrentStepIndex > 0;
    public bool CanGoNext => CurrentStepIndex < Steps.Count - 1;
    public string NextText => CanGoNext ? $"Next: {Steps[CurrentStepIndex + 1].NavTitle}" : "Write";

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
