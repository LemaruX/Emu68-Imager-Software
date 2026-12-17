// Settings of the selected Amiga partition. Writes straight through to the partition, and tells
// its area so the bar and table redraw. What may be changed follows the current imager: the
// default Workbench partition keeps its names and flags, DosType and Mask are never changed,
// and a value the current imager wouldn't accept turns its box red but is kept.
using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Emu68Imager.Core.Disk;

namespace Emu68Imager.App.ViewModels;

public partial class AmigaPartitionViewModel(Partition partition, PartitionArea area, Func<IUserDialogs> dialogs,
    string importFolder) : ObservableObject
{
    private AmigaSettings S => partition.Amiga!;

    public Partition Partition => partition;
    public string Title => $"{S.VolumeName} ({S.DeviceName}) settings";

    public string DeviceName { get => S.DeviceName; set => Set(S.DeviceName, value, v => S.DeviceName = v); }
    public bool CanRenameDevice => S.CanRenameDevice;
    public bool DeviceNameIsInvalid => !DiskFields.IsName(S.DeviceName, 15);

    public string VolumeName { get => S.VolumeName; set => Set(S.VolumeName, value, v => S.VolumeName = v); }
    public bool CanRenameVolume => S.CanRenameVolume;
    public bool VolumeNameIsInvalid => !DiskFields.IsName(S.VolumeName, 15);

    public string DosType => S.DosType;
    public string Mask => S.Mask;

    public string MaxTransfer { get => S.MaxTransfer; set => Set(S.MaxTransfer, value, v => S.MaxTransfer = v); }
    public bool MaxTransferIsInvalid => !DiskFields.IsHex8(S.MaxTransfer);

    public string Buffers { get => S.Buffers; set => Set(S.Buffers, value, v => S.Buffers = v); }
    public bool BuffersIsInvalid => !DiskFields.IsNumber(S.Buffers);

    public string Priority { get => S.Priority; set => Set(S.Priority, value, v => S.Priority = v); }
    public bool PriorityIsInvalid => !DiskFields.IsNumber(S.Priority);

    public bool Bootable { get => S.IsBootable; set => Set(S.IsBootable, value, v => S.IsBootable = v); }
    public bool CanChangeBootable => S.CanChangeBootable;

    public bool Mountable { get => S.IsMountable; set => Set(S.IsMountable, value, v => S.IsMountable = v); }
    public bool CanChangeMountable => S.CanChangeMountable;

    // ---- Files copied onto the partition when the disk is written ----

    public bool CanImportFiles => partition.CanImportFiles;
    public bool HasImportFolder => partition.ImportedFilesPath.Length > 0;

    public string ImportFolderText => !CanImportFiles
        ? "Files can't be copied to the default Workbench partition."
        : HasImportFolder
            ? $"{partition.ImportedFilesPath} ({ByteSize.Format(partition.ImportedFilesSpaceBytes)})"
            : "No folder chosen";

    [ObservableProperty]
    private string _importMessage = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ChooseImportFolderCommand))]
    private bool _isMeasuring;

    [RelayCommand(CanExecute = nameof(CanChooseFolder))]
    private async Task ChooseImportFolder()
    {
        ImportMessage = "";
        var folder = await dialogs().PickFolderAsync("Select path to files to import", importFolder);
        if (folder is null) return;

        IsMeasuring = true;
        long bytes;
        try
        {
            bytes = await Task.Run(() => FolderSize(folder));
        }
        finally
        {
            IsMeasuring = false;
        }

        if (bytes > partition.SizeBytes)
        {
            ImportMessage = "Insufficient space on partition for files!";
            return;
        }
        partition.ImportedFilesPath = folder;
        partition.ImportedFilesSpaceBytes = bytes;
        ImportChanged();
    }

    private bool CanChooseFolder() => CanImportFiles && !IsMeasuring;

    [RelayCommand]
    private void ClearImportFolder()
    {
        partition.ImportedFilesPath = "";
        partition.ImportedFilesSpaceBytes = 0;
        ImportMessage = "";
        ImportChanged();
    }

    private void ImportChanged()
    {
        OnPropertyChanged(nameof(ImportFolderText));
        OnPropertyChanged(nameof(HasImportFolder));
        area.NotifyChanged();   // the smallest size the partition can have has changed
    }

    private static long FolderSize(string folder) =>
        new DirectoryInfo(folder)
            .EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
            .Sum(f => f.Length);

    private void Set<T>(T current, T value, Action<T> apply, [CallerMemberName] string? name = null)
    {
        if (Equals(current, value)) return;
        apply(value);
        OnPropertyChanged(name);
        OnPropertyChanged(name + "IsInvalid");
        OnPropertyChanged(nameof(Title));
        area.NotifyChanged();
    }
}
