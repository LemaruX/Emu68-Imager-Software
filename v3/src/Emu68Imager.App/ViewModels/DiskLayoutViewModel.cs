// Step 4: the disk or image to write to, the disk type, and the partitions.
// The partition rules are in Emu68Imager.Core.Disk; this only connects them to the page.
// The disks and sizes are dummy data for now; later the disk list comes from Hst.Imager.Core.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.ViewModels;

/// <param name="Path">The disk's name for writing, saved as OutputPath, e.g. \\.\PhysicalDrive2.</param>
public record DiskChoice(string Name, long SizeBytes, string Path)
{
    public override string ToString() => $"{Name} · {ByteSize.Format(SizeBytes)}";
}

// Settings of the selected Amiga partition. Writes straight through to the partition, and
// tells its area so the bar and table redraw.
public partial class AmigaDetailsViewModel(Partition partition, PartitionArea area) : ObservableObject
{
    private AmigaSettings S => partition.Amiga!;

    public string Title => $"{partition.Name} settings";

    public string DeviceName { get => S.DeviceName; set => Set(S.DeviceName, value, v => S.DeviceName = v); }
    public string VolumeName
    {
        get => S.VolumeName;
        set => Set(S.VolumeName, value, v => { S.VolumeName = v; partition.Name = v; });
    }
    public string DosType { get => S.DosType; set => Set(S.DosType, value, v => S.DosType = v); }
    public string Mask { get => S.Mask; set => Set(S.Mask, value, v => S.Mask = v); }
    public string MaxTransfer { get => S.MaxTransfer; set => Set(S.MaxTransfer, value, v => S.MaxTransfer = v); }
    public int Buffers { get => S.Buffers; set => Set(S.Buffers, value, v => S.Buffers = v); }
    public int Priority { get => S.Priority; set => Set(S.Priority, value, v => S.Priority = v); }
    public bool Bootable { get => S.Bootable; set => Set(S.Bootable, value, v => S.Bootable = v); }
    public bool Mountable { get => S.Mountable; set => Set(S.Mountable, value, v => S.Mountable = v); }

    public string ImportFolderText => S.ImportFolder ?? "No folder chosen";
    public bool HasImportFolder => S.ImportFolder is not null;

    [RelayCommand]
    private void ChooseImportFolder()
    {
        // Dummy: later this opens a folder picker.
        S.ImportFolder = $"~/Amiga/Import/{partition.Name}";
        OnPropertyChanged(nameof(ImportFolderText));
        OnPropertyChanged(nameof(HasImportFolder));
    }

    [RelayCommand]
    private void ClearImportFolder()
    {
        S.ImportFolder = null;
        OnPropertyChanged(nameof(ImportFolderText));
        OnPropertyChanged(nameof(HasImportFolder));
    }

    private void Set<T>(T current, T value, System.Action<T> apply, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(current, value)) return;
        apply(value);
        OnPropertyChanged(name);
        OnPropertyChanged(nameof(Title));
        area.NotifyChanged();
    }
}

public partial class DiskLayoutViewModel : StepViewModel
{
    public DiskLayoutViewModel() : base(4, "Disk layout", "Set up the disk",
        "Choose where to write, then size the partitions. Drag the edges in a bar, or type exact sizes in the table.")
    {
        _selectedDisk = Disks[0];
        Rebuild();
    }

    // ---- Where to write. Settings: OutputType, OutputPath ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WriteToImage))]
    private bool _writeToDisk = true;

    public bool WriteToImage => !WriteToDisk;

    public IReadOnlyList<DiskChoice> Disks { get; } =
    [
        new("Disk 2 · SD Card (removable)", 16 * ByteSize.GiB - 300 * ByteSize.MiB, @"\\.\PhysicalDrive2"),
        new("Disk 3 · USB Drive (removable)", 64 * ByteSize.GiB - 1 * ByteSize.GiB, @"\\.\PhysicalDrive3"),
    ];

    [ObservableProperty]
    private DiskChoice _selectedDisk;

    [ObservableProperty]
    private string _imagePath = "~/Emu68/Emu68Imager.img";

    [ObservableProperty]
    private string _imageSizeText = "8 GiB";

    [RelayCommand]
    private void RefreshDisks()
    {
        // Later: list the disks again with Hst.Imager.Core.
    }

    partial void OnWriteToDiskChanged(bool value) => Rebuild();
    partial void OnSelectedDiskChanged(DiskChoice value) => Rebuild();

    partial void OnImageSizeTextChanged(string value)
    {
        if (ByteSize.TryParse(value, out var bytes) && bytes >= ByteSize.GiB) Rebuild();
    }

    private long TargetSizeBytes =>
        WriteToDisk ? SelectedDisk.SizeBytes
        : ByteSize.TryParse(ImageSizeText, out var bytes) && bytes >= ByteSize.GiB ? bytes : 8 * ByteSize.GiB;

    public string TargetText => $"Total size: {ByteSize.Format(TargetSizeBytes)}";

    // ---- Disk type and mode. Setting: DiskType ----

    public IReadOnlyList<string> DiskTypes { get; } = ["MBR", "GPT"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DiskTypeHelp))]
    private int _diskTypeIndex;

    public DiskType DiskType => DiskTypeIndex == 1 ? DiskType.Gpt : DiskType.Mbr;

    public string DiskTypeHelp => DiskType == DiskType.Mbr
        ? "MBR works on every Raspberry Pi. Amiga partitions go inside ID 76 partitions."
        : "GPT allows more and larger partitions. Amiga partitions go inside Amiga host partitions.";

    partial void OnDiskTypeIndexChanged(int value) => Rebuild();

    // Simple shows the default partitions only; Advanced adds, deletes and edits every setting.
    [ObservableProperty]
    private bool _isAdvanced;

    public bool IsSimple
    {
        get => !IsAdvanced;
        set => IsAdvanced = !value;
    }

    partial void OnIsAdvancedChanged(bool value) => OnPropertyChanged(nameof(IsSimple));

    // ---- Partitions ----

    [ObservableProperty]
    private PartitionListViewModel? _disk;

    // The Amiga partitions inside the Amiga host chosen in the disk bar.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AmigaTitle), nameof(HasAmiga))]
    private PartitionListViewModel? _amiga;

    private Partition? _amigaHost;

    public bool HasAmiga => Amiga is not null;
    public string AmigaTitle => _amigaHost is null ? "" : $"Amiga partitions inside {_amigaHost.Name} ({HostTypeText})";

    [ObservableProperty]
    private AmigaDetailsViewModel? _amigaDetails;

    public string HostTypeText => DiskType == DiskType.Mbr ? "ID 76" : "Amiga host";

    private void Rebuild()
    {
        if (Disk is not null) Disk.PropertyChanged -= OnDiskSelectionChanged;

        var layout = DiskLayout.CreateDefault(DiskType, TargetSizeBytes);
        Disk = new PartitionListViewModel(layout.Area, DiskTypeText, NewDiskPartitionName);
        Disk.PropertyChanged += OnDiskSelectionChanged;
        ShowAmigaHost(layout.Area.Partitions.FirstOrDefault(p => p.Kind == PartitionKind.AmigaHost));
        OnPropertyChanged(nameof(TargetText));
        OnPropertyChanged(nameof(HostTypeText));
    }

    private void OnDiskSelectionChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        // Choosing an Amiga host in the disk bar shows its Amiga partitions. Choosing anything
        // else keeps the last one showing.
        if (e.PropertyName == nameof(PartitionListViewModel.Selection) &&
            Disk?.Selection?.Partition is { Kind: PartitionKind.AmigaHost } host && host != _amigaHost)
            ShowAmigaHost(host);

        // A deleted Amiga host takes its Amiga partitions with it.
        if (_amigaHost is not null && Disk is not null && !Disk.Area.Partitions.Contains(_amigaHost))
            ShowAmigaHost(Disk.Area.Partitions.FirstOrDefault(p => p.Kind == PartitionKind.AmigaHost));
    }

    private void ShowAmigaHost(Partition? host)
    {
        if (Amiga is not null) Amiga.PropertyChanged -= OnAmigaSelectionChanged;
        _amigaHost = host;
        Amiga = host?.Children is { } children
            ? new PartitionListViewModel(children, _ => "Amiga", _ => NewAmigaName(children), p => SetUpNewAmiga(p, children))
            : null;
        if (Amiga is not null) Amiga.PropertyChanged += OnAmigaSelectionChanged;
        UpdateAmigaDetails();
        OnPropertyChanged(nameof(AmigaTitle));
    }

    private void OnAmigaSelectionChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PartitionListViewModel.SelectedRow)) UpdateAmigaDetails();
    }

    private void UpdateAmigaDetails() =>
        AmigaDetails = Amiga?.SelectedRow?.Partition is { Amiga: not null } p ? new AmigaDetailsViewModel(p, Amiga.Area) : null;

    private string DiskTypeText(PartitionKind kind) => kind switch
    {
        PartitionKind.Fat32 => "FAT32",
        _ => HostTypeText,
    };

    private string NewDiskPartitionName(PartitionKind kind) =>
        UniqueName(Disk!.Area, kind == PartitionKind.Fat32 ? "FAT32 " : "Amiga ");

    private static string NewAmigaName(PartitionArea area) => UniqueName(area, "Work");

    // First unused name of the form "Work2", "Work3"...
    private static string UniqueName(PartitionArea area, string prefix)
    {
        var names = area.Partitions.Select(p => p.Name).ToHashSet();
        for (int i = 2; ; i++)
            if (!names.Contains($"{prefix}{i}")) return $"{prefix}{i}";
    }

    // Gives a new Amiga partition the first free device name (DH0, DH1...).
    private static void SetUpNewAmiga(Partition partition, PartitionArea area)
    {
        var used = area.Partitions.Where(p => p != partition).Select(p => p.Amiga?.DeviceName).ToHashSet();
        for (int i = 0; ; i++)
        {
            if (used.Contains($"DH{i}")) continue;
            partition.Amiga!.DeviceName = $"DH{i}";
            partition.Amiga.VolumeName = partition.Name;
            partition.Amiga.Priority = -1;
            area.NotifyChanged();
            return;
        }
    }

    // The partitions in a settings file are kept as they are for now: the page shows the
    // default layout for the disk, and saving writes the file's partitions back unchanged.
    public override void LoadSettings(SettingsFile file, ICollection<string> warnings)
    {
        var diskType = file.Get("DiskType");
        if (string.Equals(diskType, "GPT", StringComparison.OrdinalIgnoreCase)) DiskTypeIndex = 1;
        else if (string.Equals(diskType, "MBR", StringComparison.OrdinalIgnoreCase)) DiskTypeIndex = 0;

        var outputType = file.Get("OutputType");
        var path = file.Get("OutputPath") ?? "";
        if (string.Equals(outputType, "Image", StringComparison.OrdinalIgnoreCase))
        {
            if (long.TryParse(file.GptMbrDisk.Rows.FirstOrDefault()?["DiskSizeBytes"], NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out var size) && size > 0)
                ImageSizeText = ByteSize.Format(size);
            if (path.Length > 0) ImagePath = path;
            WriteToDisk = false;
        }
        else if (string.Equals(outputType, "Disk", StringComparison.OrdinalIgnoreCase))
        {
            WriteToDisk = true;
            var disk = Disks.FirstOrDefault(d => string.Equals(d.Path, path, StringComparison.OrdinalIgnoreCase));
            if (disk is not null)
                SelectedDisk = disk;
            else if (path.Length > 0)
                warnings.Add($"The settings file writes to {path}, which isn't connected. Choose the disk again in step 4.");
        }
    }

    public override void SaveSettings(SettingsFile file)
    {
        file.Set("DiskType", DiskType == DiskType.Gpt ? "GPT" : "MBR");
        file.Set("OutputType", WriteToDisk ? "Disk" : "Image");
        file.Set("OutputPath", WriteToDisk ? SelectedDisk.Path : ImagePath);
    }
}
