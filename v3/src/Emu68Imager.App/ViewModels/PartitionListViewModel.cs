// One bar and its table: the partitions of a PartitionArea and the selection shared by the bar
// and the table. Used twice on the Disk layout page: for the disk, and for the Amiga partitions
// inside the selected Amiga host. Adding and deleting need the whole disk, so they are on
// DiskLayoutViewModel.
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.RegularExpressions;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Emu68Imager.App.Controls;
using Emu68Imager.Core.Disk;

namespace Emu68Imager.App.ViewModels;

// One row of the table.
public partial class PartitionRowViewModel(PartitionArea area, Partition partition, string typeText) : ObservableObject
{
    public Partition Partition { get; } = partition;
    public string TypeText { get; } = typeText;
    public IBrush Swatch => new SolidColorBrush(PartitionBar.ColourOf(Partition));

    // FAT32 volume names: the current imager allows letters, digits and _, at most 11.
    public string Name
    {
        get => Partition.Name;
        set
        {
            if (!CanRename || value == Partition.VolumeName) return;
            Partition.VolumeName = value;
            area.NotifyChanged();
        }
    }

    public bool CanRename => Partition.Kind == PartitionKind.Fat32 && Partition.CanRenameVolume;

    // As in the current imager, a name it wouldn't accept turns the box red but is kept.
    public bool NameIsInvalid => CanRename && !DiskFields.IsName(Partition.VolumeName, 11);

    public string DeviceName => Partition.Amiga?.DeviceName ?? "";

    // Typed sizes like "2 GiB" or "512" (MiB); anything that is not a size puts the old one back.
    public string SizeText
    {
        get => ByteSize.Format(Partition.SizeBytes);
        set
        {
            if (ByteSize.TryParse(value, out var bytes)) area.Resize(Partition, bytes);
            OnPropertyChanged();   // show the size actually set, rounded and clamped
        }
    }

    public bool CanMove => Partition.CanMove;

    public string StartText => ByteSize.Format(Partition.StartBytes);

    // Free space either side: typing a new amount moves the partition.
    public string FreeBeforeText
    {
        get => ByteSize.Format(area.FreeBefore(Partition));
        set
        {
            if (ByteSize.TryParse(value, out var bytes))
                area.Move(Partition, Partition.StartBytes - area.FreeBefore(Partition) + bytes);
            OnPropertyChanged();
        }
    }

    public string FreeAfterText
    {
        get => ByteSize.Format(area.FreeAfter(Partition));
        set
        {
            if (ByteSize.TryParse(value, out var bytes))
                area.Move(Partition, Partition.StartBytes + area.FreeAfter(Partition) - bytes);
            OnPropertyChanged();
        }
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(NameIsInvalid));
        OnPropertyChanged(nameof(DeviceName));
        OnPropertyChanged(nameof(SizeText));
        OnPropertyChanged(nameof(FreeBeforeText));
        OnPropertyChanged(nameof(FreeAfterText));
        OnPropertyChanged(nameof(StartText));
        OnPropertyChanged(nameof(Swatch));
    }
}

public partial class PartitionListViewModel : ObservableObject
{
    private readonly Func<Partition, string> _typeText;

    // typeText: what the Type column shows for a partition.
    public PartitionListViewModel(PartitionArea area, Func<Partition, string> typeText)
    {
        Area = area;
        _typeText = typeText;
        area.Changed += OnAreaChanged;
        SyncRows();
        SelectedRow = Rows.FirstOrDefault();
    }

    public PartitionArea Area { get; }
    public ObservableCollection<PartitionRowViewModel> Rows { get; } = [];

    // What is selected in the bar: a partition or free space.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedPartition))]
    private Segment? _selection;

    public Partition? SelectedPartition => Selection?.Partition;

    // What is selected in the table: always a partition.
    [ObservableProperty]
    private PartitionRowViewModel? _selectedRow;

    // The result of the last action, when it couldn't be done.
    [ObservableProperty]
    private string _message = "";

    public string FreeText => $"Free space: {ByteSize.Format(Area.FreeBytes)} of {ByteSize.Format(Area.SizeBytes)}";

    /// <summary>Raised after any change to the partitions.</summary>
    public event Action? Changed;

    public void Select(Partition partition) => Selection = Area.SegmentOf(partition);

    // Keep the bar and the table on the same partition.
    partial void OnSelectionChanged(Segment? value)
    {
        Message = "";
        if (value?.Partition is { } partition)
            SelectedRow = Rows.FirstOrDefault(r => r.Partition == partition);
        else
            SelectedRow = null;   // free space has no row
    }

    partial void OnSelectedRowChanged(PartitionRowViewModel? value)
    {
        if (value is not null && Selection?.Partition != value.Partition)
            Selection = Area.SegmentOf(value.Partition);
    }

    private void OnAreaChanged()
    {
        SyncRows();
        foreach (var row in Rows) row.Refresh();

        // The selected segment may have moved or changed size: find it again.
        Selection = Selection switch
        {
            { Partition: { } p } when Area.Partitions.Contains(p) => Area.SegmentOf(p),
            { IsFree: true } free => Area.FreeSegmentAt(free.StartBytes),
            _ => null,
        };
        OnPropertyChanged(nameof(FreeText));
        MoveSpaceToEndCommand.NotifyCanExecuteChanged();
        Changed?.Invoke();
    }

    private void SyncRows()
    {
        var partitions = Area.Partitions;
        if (Rows.Select(r => r.Partition).SequenceEqual(partitions)) return;

        var selected = SelectedRow?.Partition;
        var existing = Rows.ToDictionary(r => r.Partition);
        Rows.Clear();
        foreach (var p in partitions)
            Rows.Add(existing.TryGetValue(p, out var row) ? row : new PartitionRowViewModel(Area, p, _typeText(p)));
        SelectedRow = Rows.FirstOrDefault(r => r.Partition == selected);
    }

    // "Move space to end": greyed out when there is no gap to close.
    [RelayCommand(CanExecute = nameof(CanMoveSpaceToEnd))]
    private void MoveSpaceToEnd() => Area.RemoveFreeSpace();

    private bool CanMoveSpaceToEnd() => Area.HasFreeSpaceToMove;
}

/// <summary>The current imager's checks on typed names and numbers (Update-UITextbox).</summary>
public static partial class DiskFields
{
    /// <summary>Letters, digits and _, at most <paramref name="maxLength"/> long.</summary>
    public static bool IsName(string text, int maxLength) => text.Length <= maxLength && NameRegex().IsMatch(text);

    /// <summary>Digits (and dots): so a negative number is refused, as in the current imager.</summary>
    public static bool IsNumber(string text) => NumberRegex().IsMatch(text);

    /// <summary>"0x" and hex digits, 8 characters in all.</summary>
    public static bool IsHex8(string text) => text.Length == 8 && HexRegex().IsMatch(text);

    [GeneratedRegex(@"^[a-zA-Z0-9_]+$")]
    private static partial Regex NameRegex();

    [GeneratedRegex(@"^[\d\.]+$")]
    private static partial Regex NumberRegex();

    [GeneratedRegex(@"^0x[0-9a-fA-F]+$")]
    private static partial Regex HexRegex();
}
