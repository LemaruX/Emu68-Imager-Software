// Step 4: the disk or image to write to, the disk type, and the partitions.
// The rules are in Emu68Imager.Core.Disk (taken from the current imager); this connects them to
// the page, asks before anything is thrown away, and loads and saves the disk tables.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.ViewModels;

public record DiskTypeChoice(DiskType Type, string FriendlyName)
{
    public override string ToString() => FriendlyName;
}

public record AddPositionChoice(AddPosition Value, string Label)
{
    public override string ToString() => Label;
}

public partial class DiskLayoutViewModel : StepViewModel
{
    private readonly Func<IReadOnlyList<TargetDisk>> _listDisks;
    private AmigaOsViewModel? _os;
    private readonly AppFolders _folders;

    // True while the page changes its own values (loading, or putting back a choice the user
    // cancelled), so those changes don't ask questions or reset the disk.
    private bool _quiet;

    public DiskLayoutViewModel(Func<IReadOnlyList<TargetDisk>>? listDisks = null, AppFolders? folders = null)
        : base(4, "Disk layout", "Set up the disk",
        "Choose where to write, then size the partitions. Drag the edges in a bar, or type exact sizes in the table.")
    {
        _listDisks = listDisks ?? TargetDisks.List;
        _folders = folders ?? new AppFolders(AppContext.BaseDirectory);
        DiskTypes = DiskSetup.DiskTypes(InputDataStore.Current).Select(t => new DiskTypeChoice(t.Type, t.FriendlyName)).ToList();
        _selectedDiskType = DiskTypes.FirstOrDefault(t => DiskSetup.DiskTypes(InputDataStore.Current)
                                .Any(d => d.Type == t.Type && d.IsDefault))
                            ?? DiskTypes.FirstOrDefault() ?? new DiskTypeChoice(DiskType.Mbr, "MBR");
        _selectedAddPosition = AddPositions[0];
        _selectedAmigaAddPosition = AddPositions[0];
        RefreshDisks();
    }

    /// <summary>Set by the page: OK/Cancel questions and pickers.</summary>
    public IUserDialogs Dialogs { get; set; } = new NoDialogs();

    /// <summary>Deleting the default Amiga partition turns off the OS install on the Amiga OS step, as in the current imager.</summary>
    public void Follow(AmigaOsViewModel os) => _os = os;

    private bool InstallOsFiles => _os?.InstallOsFiles ?? true;

    private void SetInstallOsFiles(bool value)
    {
        if (_os is not null) _os.InstallOsFiles = value;
    }

    private static DiskSetup SetupFor(DiskType type) => DiskSetup.For(type, InputDataStore.Current);

    // ---- Where to write. Settings: OutputType, OutputPath ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WriteToImage), nameof(TargetText))]
    private bool _writeToDisk = true;

    public bool WriteToImage => !WriteToDisk;

    public ObservableCollection<TargetDisk> Disks { get; } = [];
    public bool HasNoDisks => Disks.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TargetText))]
    private TargetDisk? _selectedDisk;

    // What is saved as OutputPath for a disk: kept from a loaded file even if that disk isn't connected.
    private string _diskPath = "";

    [ObservableProperty]
    private string _imagePath = "";

    /// <summary>The image size: a number and a unit, as in the current imager.</summary>
    public SizeEntry ImageSize { get; } = new("GiB");

    public string ImageSizeText => Layout is null ? "" : ByteSize.Format(Layout.DiskSizeBytes);

    [ObservableProperty]
    private string _imageMessage = "";

    // As in the current imager, an image's size is set once; resetting the disk frees it again.
    public bool ImageSizeIsSet => WriteToImage && Layout is not null;
    public bool CanSetImageSize => WriteToImage && Layout is null;

    // OutputType as loaded, written back until a disk or image is chosen.
    private string _loadedOutputType = "";

    public string TargetText => Layout is null
        ? (WriteToDisk ? "Choose a disk to set up its partitions." : "Set the image size to set up its partitions.")
        : $"Total size: {ByteSize.Format(Layout.DiskSizeBytes)}";

    [RelayCommand]
    private void RefreshDisks()
    {
        var keep = SelectedDisk?.OutputPath ?? _diskPath;
        var disks = _listDisks();
        RunQuietly(() =>
        {
            Disks.Clear();
            foreach (var d in disks) Disks.Add(d);
            SelectedDisk = Disks.FirstOrDefault(d => string.Equals(d.OutputPath, keep, StringComparison.OrdinalIgnoreCase));
        });
        OnPropertyChanged(nameof(HasNoDisks));
    }

    partial void OnWriteToDiskChanged(bool value)
    {
        OnPropertyChanged(nameof(ImageSizeIsSet));
        OnPropertyChanged(nameof(CanSetImageSize));
        if (_quiet || Layout is null) return;
        _ = ConfirmThen("Changing Output Device",
            "You are about to change the output device but you have already started setting up the disk. " +
            "This will reset the disk set up. Please confirm you wish to do this.",
            ok: () =>
            {
                RunQuietly(() => SelectedDisk = null);
                _diskPath = "";
                ImagePath = "";
                SetLayout(null);
                SetInstallOsFiles(true);
            },
            cancel: () => RunQuietly(() => WriteToDisk = !value));
    }

    partial void OnSelectedDiskChanged(TargetDisk? oldValue, TargetDisk? newValue)
    {
        if (_quiet || newValue is null) return;
        if (Layout is null)
        {
            _diskPath = newValue.OutputPath;
            SetLayout(DiskLayout.CreateDefault(SetupFor(DiskType), newValue.SizeBytes));
            return;
        }
        // The same partitions on the new disk, if they fit.
        if (Layout.TryChangeDiskSize(newValue.SizeBytes, out var changed))
        {
            _diskPath = newValue.OutputPath;
            SetLayout(changed);
            return;
        }
        _ = ConfirmThen("Disk Too Small",
            $"The partitions you have set up don't fit on {newValue.FriendlyName}. To use this disk the disk set up will be reset. " +
            "Please confirm you wish to do this.",
            ok: () =>
            {
                _diskPath = newValue.OutputPath;
                SetLayout(DiskLayout.CreateDefault(SetupFor(DiskType), newValue.SizeBytes));
            },
            cancel: () => RunQuietly(() => SelectedDisk = oldValue));
    }

    [RelayCommand]
    private async Task ChooseImagePath()
    {
        if (await Dialogs.PickImageFileAsync(_folders.SavedOutputImages) is { } path) ImagePath = path;
    }

    [RelayCommand]
    private void SetImageSize()
    {
        ImageMessage = "";
        if (!ImageSize.TryGetBytes(out var bytes, out var problem))
        {
            ImageMessage = ImageSize.IsEmpty ? problem : "Size of image must be a number!";
            return;
        }
        var layout = DiskLayout.CreateDefault(SetupFor(DiskType), bytes);
        if (!layout.AmigaPartitions.Any())
        {
            ImageMessage = "The image is too small for the default partitions.";
            return;
        }
        SetLayout(layout);
    }

    // ---- Disk type. Setting: DiskType ----

    public IReadOnlyList<DiskTypeChoice> DiskTypes { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DiskType), nameof(DiskTypeHelp))]
    private DiskTypeChoice _selectedDiskType;

    public DiskType DiskType => SelectedDiskType.Type;

    public string DiskTypeHelp => DiskType == DiskType.Mbr
        ? "MBR works on every Raspberry Pi. Amiga partitions go inside ID 76 partitions."
        : "GPT allows more partitions. Amiga partitions go inside Amiga partitions on the disk.";

    partial void OnSelectedDiskTypeChanged(DiskTypeChoice? oldValue, DiskTypeChoice newValue)
    {
        if (_quiet) return;
        if (Layout is null || Layout.Type == newValue.Type) return;
        long size = Layout.DiskSizeBytes;
        _ = ConfirmThen("Changing Disk Type",
            "You are changing disk types but have already started setting up the disk. This will reset the set up. " +
            "Please confirm you wish to do this.",
            ok: () => SetLayout(DiskLayout.CreateDefault(SetupFor(newValue.Type), size)),
            cancel: () => RunQuietly(() => SelectedDiskType = oldValue ?? newValue));
    }

    [RelayCommand]
    private Task Reset() => ConfirmThen("About to reset Disks",
        "You are about to reset the disk set up. Please confirm you wish to do this.",
        ok: () =>
        {
            // A disk gets the default partitions again; an image's size can be set again.
            SetLayout(WriteToDisk && SelectedDisk is { } disk ? DiskLayout.CreateDefault(SetupFor(DiskType), disk.SizeBytes) : null);
            SetInstallOsFiles(true);
        },
        cancel: () => { });

    // ---- The partitions ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLayout), nameof(TargetText), nameof(ImageSizeIsSet), nameof(CanSetImageSize), nameof(ImageSizeText))]
    private DiskLayout? _layout;

    public bool HasLayout => Layout is not null;

    [ObservableProperty]
    private PartitionListViewModel? _disk;

    // The Amiga partitions inside the Amiga partition chosen in the disk bar.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAmiga), nameof(AmigaTitle))]
    private PartitionListViewModel? _amiga;

    private Partition? _amigaHost;

    public bool HasAmiga => Amiga is not null;

    public string AmigaTitle => _amigaHost is null ? "" : $"Amiga partitions inside {HostText}";

    private string HostText => DiskType == DiskType.Mbr ? "the ID 76 partition" : "the Amiga partition";

    [ObservableProperty]
    private AmigaPartitionViewModel? _amigaDetails;

    private void SetLayout(DiskLayout? layout)
    {
        if (Disk is not null)
        {
            Disk.PropertyChanged -= OnDiskSelectionChanged;
            Disk.Changed -= OnDiskChanged;
        }
        if (layout is not null && layout.Type != DiskType)
            RunQuietly(() => SelectedDiskType = DiskTypes.FirstOrDefault(t => t.Type == layout.Type) ?? SelectedDiskType);

        Layout = layout;
        Disk = layout is null ? null : new PartitionListViewModel(layout.Area, TypeText);
        if (Disk is not null)
        {
            Disk.PropertyChanged += OnDiskSelectionChanged;
            Disk.Changed += OnDiskChanged;
        }
        AddTypes = layout?.Setup.UserAddable.ToList() ?? [];
        SelectedAddType = AddTypes.FirstOrDefault(t => t.DefaultUserAdd) ?? AddTypes.FirstOrDefault();
        ShowAmigaHost(layout?.AmigaHosts.FirstOrDefault());
        UpdateAddHints();
    }

    private static string TypeText(Partition p) => p.Code switch
    {
        "ID76" => "ID 76 (Amiga)",
        "System" => "Emu68 boot (FAT32)",
        "Data" => "FAT32",
        "Amiga" when p.Kind == PartitionKind.AmigaHost => "Amiga",
        _ => p.Code,
    };

    private void OnDiskSelectionChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PartitionListViewModel.Selection)) return;
        // Choosing an Amiga host in the disk bar shows its Amiga partitions; anything else keeps
        // the last one showing.
        if (Disk?.SelectedPartition is { Kind: PartitionKind.AmigaHost } host && host != _amigaHost)
            ShowAmigaHost(host);
        UpdateAddHints();
    }

    private void OnDiskChanged()
    {
        // A deleted Amiga host takes its Amiga partitions with it.
        if (_amigaHost is not null && Layout is not null && !Layout.Area.Partitions.Contains(_amigaHost))
            ShowAmigaHost(Layout.AmigaHosts.FirstOrDefault());
        OnPropertyChanged(nameof(TargetText));
        UpdateAddHints();
    }

    private void ShowAmigaHost(Partition? host)
    {
        if (Amiga is not null)
        {
            Amiga.PropertyChanged -= OnAmigaSelectionChanged;
            Amiga.Changed -= UpdateAddHints;
        }
        _amigaHost = host;
        Amiga = host?.Children is { } children ? new PartitionListViewModel(children, _ => "Amiga") : null;
        if (Amiga is not null)
        {
            Amiga.PropertyChanged += OnAmigaSelectionChanged;
            Amiga.Changed += UpdateAddHints;
        }
        UpdateAmigaDetails();
        OnPropertyChanged(nameof(AmigaTitle));
    }

    private void OnAmigaSelectionChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PartitionListViewModel.SelectedRow)) return;
        UpdateAmigaDetails();
        UpdateAddHints();
    }

    private void UpdateAmigaDetails()
    {
        if (Amiga?.SelectedRow?.Partition is { Amiga: not null } p)
        {
            if (AmigaDetails?.Partition != p) AmigaDetails = new AmigaPartitionViewModel(p, Amiga.Area, () => Dialogs, _folders.ImportFiles);
        }
        else AmigaDetails = null;
    }

    // ---- Adding partitions ----

    public IReadOnlyList<AddPositionChoice> AddPositions { get; } =
    [
        new(AddPosition.AtEnd, "At end of disk"),
        new(AddPosition.LeftOfSelected, "Left of selected partition"),
        new(AddPosition.RightOfSelected, "Right of selected partition"),
    ];

    [ObservableProperty]
    private IReadOnlyList<PartitionTypeInfo> _addTypes = [];

    [ObservableProperty]
    private PartitionTypeInfo? _selectedAddType;

    [ObservableProperty]
    private AddPositionChoice _selectedAddPosition;

    public SizeEntry AddSize { get; } = new("GiB");

    [ObservableProperty]
    private string _addHint = "";

    [ObservableProperty]
    private AddPositionChoice _selectedAmigaAddPosition;

    public SizeEntry AmigaAddSize { get; } = new("GiB");

    [ObservableProperty]
    private string _amigaAddHint = "";

    partial void OnSelectedAddTypeChanged(PartitionTypeInfo? value) => UpdateAddHints();
    partial void OnSelectedAddPositionChanged(AddPositionChoice value) => UpdateAddHints();
    partial void OnSelectedAmigaAddPositionChanged(AddPositionChoice value) => UpdateAddHints();

    // What can be added where, shown next to the size box.
    private void UpdateAddHints()
    {
        AddHint = Layout is null || SelectedAddType is null ? ""
            : Layout.SizesForNew(SelectedAddType, SelectedAddPosition.Value, Disk?.SelectedPartition) is { } sizes
                ? $"From {ByteSize.Format(sizes.Minimum)} to {ByteSize.Format(sizes.Maximum)}"
                : Layout.CanAddDiskPartition(SelectedAddType, SelectedAddPosition.Value, Disk?.SelectedPartition) ?? "";
        AmigaAddHint = Layout is null || _amigaHost is null ? ""
            : Layout.SizesForNew(_amigaHost, SelectedAmigaAddPosition.Value, Amiga?.SelectedPartition) is { } amigaSizes
                ? $"From {ByteSize.Format(amigaSizes.Minimum)} to {ByteSize.Format(amigaSizes.Maximum)}"
                : Layout.CanAddAmigaPartition(_amigaHost, SelectedAmigaAddPosition.Value, Amiga?.SelectedPartition) ?? "";
    }

    [RelayCommand]
    private void AddDiskPartition()
    {
        if (Layout is null || Disk is null || SelectedAddType is not { } type) return;
        var position = SelectedAddPosition.Value;
        var selected = Disk.SelectedPartition;
        if (Layout.CanAddDiskPartition(type, position, selected) is { } why)
        {
            Disk.Message = why;
            return;
        }
        if (!TrySize(AddSize, Layout.SizesForNew(type, position, selected)!.Value.Maximum, out var size, out var problem))
        {
            Disk.Message = problem;
            return;
        }
        if (Layout.AddDiskPartition(type, position, selected, size) is { } added)
        {
            AddSize.Clear();
            Disk.Select(added);
        }
    }

    [RelayCommand]
    private void AddAmigaPartition()
    {
        if (Layout is null || Amiga is null || _amigaHost is not { } host) return;
        var position = SelectedAmigaAddPosition.Value;
        var selected = Amiga.SelectedPartition;
        if (Layout.CanAddAmigaPartition(host, position, selected) is { } why)
        {
            Amiga.Message = why;
            return;
        }
        if (!TrySize(AmigaAddSize, Layout.SizesForNew(host, position, selected)!.Value.Maximum, out var size, out var problem))
        {
            Amiga.Message = problem;
            return;
        }
        if (Layout.AddAmigaPartition(host, position, selected, size) is { } added)
        {
            AmigaAddSize.Clear();
            Amiga.Select(added);
        }
    }

    // An empty box means as large as possible.
    private static bool TrySize(SizeEntry entry, long largest, out long size, out string problem)
    {
        problem = "";
        size = largest;
        return entry.IsEmpty || entry.TryGetBytes(out size, out problem);
    }

    // ---- Deleting partitions ----

    private const string NoOsWarning =
        "If you really want to do this you will not be installing ANY OS files!\n\n" +
        "All currently selected Workbench install files, and user selected packages will be unselected. If you change your " +
        "mind after deleting and want to create an image with an installed OS you will need to reset the disk (press " +
        "\"Reset disk set up\") and choose them again.\n\nPress OK to continue otherwise cancel.";

    [RelayCommand]
    private async Task DeleteDiskPartition()
    {
        if (Layout is null || Disk is null) return;
        if (Disk.SelectedPartition is not { } partition)
        {
            Disk.Message = "No partition is selected!";
            return;
        }
        if (!partition.CanDelete)
        {
            Disk.Message = $"{(DiskType == DiskType.Mbr ? "MBR" : "GPT")} Partition is default partition. Cannot delete.";
            return;
        }

        // The current imager asks only while the OS is to be installed.
        bool removesWorkbench = DiskLayout.DeletingRemovesWorkbench(partition) && InstallOsFiles;
        if (removesWorkbench)
        {
            var which = DiskType == DiskType.Mbr ? "default ID 0x76 Amiga Partition" : "default Amiga Partition";
            if (!await Dialogs.ConfirmAsync("Deleting Default Amiga Partition",
                    $"You have selected the {which} for deletion! {NoOsWarning}")) return;
        }
        if (Layout.Delete(partition) && removesWorkbench) SetInstallOsFiles(false);
    }

    [RelayCommand]
    private async Task DeleteAmigaPartition()
    {
        if (Amiga is null) return;
        if (Amiga.SelectedPartition is not { } partition)
        {
            Amiga.Message = "No partition is selected!";
            return;
        }

        // The current imager asks about the default Workbench partition every time.
        bool removesWorkbench = DiskLayout.DeletingRemovesWorkbench(partition);
        if (removesWorkbench && !await Dialogs.ConfirmAsync("Default Amiga partition selected for deletion",
                $"You have selected the default Amiga Partition for deletion! {NoOsWarning}")) return;

        if (!Amiga.Area.Remove(partition))
        {
            Amiga.Message = "Amiga Partition cannot be deleted.";
            return;
        }
        if (removesWorkbench) SetInstallOsFiles(false);
    }

    // ---- Helpers ----

    private async Task ConfirmThen(string title, string message, Action ok, Action cancel)
    {
        if (await Dialogs.ConfirmAsync(title, message)) ok();
        else cancel();
    }

    private void RunQuietly(Action action)
    {
        bool was = _quiet;
        _quiet = true;
        try { action(); }
        finally { _quiet = was; }
    }

    // ---- Settings files ----

    public override void LoadSettings(SettingsFile file, ICollection<string> warnings)
    {
        _loadedOutputType = file.Get("OutputType") ?? "";
        var diskType = file.Get("DiskType") ?? "";
        var path = file.Get("OutputPath") ?? "";
        var layout = DiskLayout.Load(file, SetupFor);

        RunQuietly(() =>
        {
            if (DiskTypes.FirstOrDefault(t => string.Equals(t.Type == DiskType.Gpt ? "GPT" : "MBR", diskType,
                    StringComparison.OrdinalIgnoreCase)) is { } type)
                SelectedDiskType = type;

            ImageMessage = "";
            if (string.Equals(_loadedOutputType, "Image", StringComparison.OrdinalIgnoreCase))
            {
                WriteToDisk = false;
                SelectedDisk = null;
                _diskPath = "";
                ImagePath = path;
                if (layout is null) ImageSize.Clear();
                else ImageSize.Show(layout.DiskSizeBytes);
            }
            else
            {
                WriteToDisk = true;
                _diskPath = path;
                RefreshDisks();
                var disk = Disks.FirstOrDefault(d => string.Equals(d.OutputPath, path, StringComparison.OrdinalIgnoreCase));
                if (disk is not null && layout is not null && disk.SizeBytes < layout.DiskSizeBytes)
                {
                    warnings.Add("The SD card you used is not available. Cannot import disk!");
                    layout = null;
                }
                else if (disk is null && path.Length > 0)
                {
                    warnings.Add($"The settings file writes to {path}, which isn't connected. Choose the disk again in step 4.");
                }
                SelectedDisk = disk;
            }
            SetLayout(layout);
        });
    }

    public override void SaveSettings(SettingsFile file)
    {
        bool chosen = Layout is not null || _diskPath.Length > 0 || ImagePath.Length > 0;
        file.Set("DiskType", DiskType == DiskType.Gpt ? "GPT" : "MBR");
        file.Set("OutputType", chosen ? (WriteToDisk ? "Disk" : "Image") : _loadedOutputType);
        file.Set("OutputPath", WriteToDisk ? _diskPath : ImagePath);
        DiskLayout.Save(Layout, file);
    }
}
