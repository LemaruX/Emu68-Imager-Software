// One bar and its table: the partitions of a PartitionArea, the selection shared by the bar
// and the table, and the add, delete and remove-free-space actions. Used twice on the Disk
// layout page: for the disk, and for the Amiga partitions inside the selected Amiga host.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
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

    public string Name
    {
        get => Partition.Name;
        set
        {
            if (value == Partition.Name || string.IsNullOrWhiteSpace(value)) return;
            Partition.Name = value;
            if (Partition.Amiga is { } amiga) amiga.VolumeName = value;   // an Amiga partition's name is its volume name
            area.NotifyChanged();
        }
    }

    public string DeviceName => Partition.Amiga?.DeviceName ?? "";

    // Typed sizes like "2 GiB" or "512"; anything that is not a size puts the old one back.
    public string SizeText
    {
        get => ByteSize.Format(Partition.SizeBytes);
        set
        {
            if (ByteSize.TryParse(value, out var bytes)) area.Resize(Partition, bytes);
            OnPropertyChanged();   // show the size actually set, rounded and clamped
        }
    }

    public string StartText => ByteSize.Format(Partition.StartBytes);

    public void Refresh()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(DeviceName));
        OnPropertyChanged(nameof(SizeText));
        OnPropertyChanged(nameof(StartText));
        OnPropertyChanged(nameof(Swatch));
    }
}

public partial class PartitionListViewModel : ObservableObject
{
    private readonly Func<PartitionKind, string> _typeText;
    private readonly Func<PartitionKind, string> _newName;
    private readonly Action<Partition>? _onAdded;

    // typeText: what the Type column shows for each kind. newName: name for a new partition.
    // onAdded: extra set-up for a new partition, such as a free device name.
    public PartitionListViewModel(PartitionArea area, Func<PartitionKind, string> typeText,
        Func<PartitionKind, string> newName, Action<Partition>? onAdded = null)
    {
        Area = area;
        _typeText = typeText;
        _newName = newName;
        _onAdded = onAdded;
        area.Changed += OnAreaChanged;
        SyncRows();
        SelectedRow = Rows.FirstOrDefault();
    }

    public PartitionArea Area { get; }
    public ObservableCollection<PartitionRowViewModel> Rows { get; } = [];

    // What is selected in the bar: a partition or free space.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDelete))]
    private Segment? _selection;

    // What is selected in the table: always a partition.
    [ObservableProperty]
    private PartitionRowViewModel? _selectedRow;

    [ObservableProperty]
    private string _message = "";

    public bool CanDelete => Selection?.Partition is { IsDefault: false };

    public string FreeText => $"Free space: {ByteSize.Format(Area.FreeBytes)} of {ByteSize.Format(Area.SizeBytes)}";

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
        OnPropertyChanged(nameof(CanDelete));
    }

    private void SyncRows()
    {
        var partitions = Area.Partitions;
        if (Rows.Select(r => r.Partition).SequenceEqual(partitions)) return;

        var selected = SelectedRow?.Partition;
        var existing = Rows.ToDictionary(r => r.Partition);
        Rows.Clear();
        foreach (var p in partitions)
            Rows.Add(existing.TryGetValue(p, out var row) ? row : new PartitionRowViewModel(Area, p, _typeText(p.Kind)));
        SelectedRow = Rows.FirstOrDefault(r => r.Partition == selected);
    }

    // Adds into the selected free space; or the first free space after the selected partition;
    // or the largest free space.
    [RelayCommand]
    private void Add(PartitionKind kind)
    {
        var free = Area.Segments().Where(s => s.IsFree).ToList();
        Segment? target = Selection is { IsFree: true } selectedFree ? selectedFree
            : Selection?.Partition is { } p ? free.Where(s => s.StartBytes >= p.EndBytes).Select(s => (Segment?)s).FirstOrDefault()
            : null;
        target ??= free.OrderByDescending(s => s.SizeBytes).Select(s => (Segment?)s).FirstOrDefault();

        if (target is null)
        {
            Message = "There is no free space. Make a partition smaller first.";
            return;
        }

        var added = Area.Add(kind, _newName(kind), target.Value.StartBytes);
        if (added is null)
        {
            Message = $"That free space is too small for a new {_typeText(kind)} partition.";
            return;
        }
        _onAdded?.Invoke(added);
        Selection = Area.SegmentOf(added);
    }

    [RelayCommand]
    private void Delete()
    {
        if (Selection?.Partition is not { } partition) return;
        if (!Area.Remove(partition))
            Message = $"{partition.Name} is needed by the imager and can't be deleted.";
    }

    [RelayCommand]
    private void RemoveFreeSpace() => Area.RemoveFreeSpace();
}
