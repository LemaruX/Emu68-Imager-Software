// A run of space holding partitions: either a whole disk, or the inside of one Amiga host
// partition. Keeps the partitions in order, never lets them overlap, and keeps every start
// and size a multiple of the alignment. The bars and tables in the app only call these
// methods, so the rules live in one place and are covered by tests.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Emu68Imager.Core.Disk;

// A piece of the area: a partition, or free space when Partition is null.
public readonly record struct Segment(long StartBytes, long SizeBytes, Partition? Partition)
{
    public bool IsFree => Partition is null;
    public long EndBytes => StartBytes + SizeBytes;
}

public sealed class PartitionArea
{
    private readonly List<Partition> _partitions = [];

    public PartitionArea(long sizeBytes, DiskRules rules)
    {
        Rules = rules;
        SizeBytes = rules.AlignDown(sizeBytes);
    }

    public DiskRules Rules { get; }
    public long SizeBytes { get; private set; }

    // Raised after any change, so bars and tables can redraw.
    public event Action? Changed;

    public IReadOnlyList<Partition> Partitions => _partitions;

    // End of the last partition: the area cannot shrink below this.
    public long UsedExtentBytes => _partitions.Count == 0 ? 0 : _partitions[^1].EndBytes;

    public long FreeBytes => SizeBytes - _partitions.Sum(p => p.SizeBytes);

    // The partitions and free gaps, left to right.
    public IReadOnlyList<Segment> Segments()
    {
        var segments = new List<Segment>();
        long at = 0;
        foreach (var p in _partitions)
        {
            if (p.StartBytes > at) segments.Add(new Segment(at, p.StartBytes - at, null));
            segments.Add(new Segment(p.StartBytes, p.SizeBytes, p));
            at = p.EndBytes;
        }
        if (SizeBytes > at) segments.Add(new Segment(at, SizeBytes - at, null));
        return segments;
    }

    public Segment SegmentOf(Partition partition) => new(partition.StartBytes, partition.SizeBytes, partition);

    // The free gap containing the given position, if there is one.
    public Segment? FreeSegmentAt(long bytes) =>
        Segments().Where(s => s.IsFree && bytes >= s.StartBytes && bytes < s.EndBytes)
                  .Select(s => (Segment?)s).FirstOrDefault();

    // Smallest size the partition can have: the rule for its kind, and for an Amiga host
    // enough room for the Amiga partitions already in it.
    public long MinimumSizeOf(Partition partition)
    {
        long minimum = Rules.MinimumBytes(partition.Kind);
        if (partition.Children is { } children)
            minimum = Math.Max(minimum, children.UsedExtentBytes + Rules.RdbOverheadBytes);
        return AlignUp(minimum);
    }

    // Largest size the partition can grow to without moving: up to the next partition or the end.
    public long MaximumSizeOf(Partition partition) => NextStart(partition) - partition.StartBytes;

    // Changes the size, keeping the start. The size is clamped to what fits and rounded to
    // the alignment. Returns the size actually set.
    public long Resize(Partition partition, long newSizeBytes)
    {
        CheckOwned(partition);
        long size = Math.Clamp(Rules.AlignDown(newSizeBytes), MinimumSizeOf(partition), MaximumSizeOf(partition));
        if (size == partition.SizeBytes) return size;

        partition.SizeBytes = size;
        partition.Children?.SetSize(size - Rules.RdbOverheadBytes);
        Changed?.Invoke();
        return size;
    }

    // Moves the partition within the free space either side of it, keeping its size.
    public long Move(Partition partition, long newStartBytes)
    {
        CheckOwned(partition);
        long start = Math.Clamp(Rules.AlignDown(newStartBytes), PreviousEnd(partition),
                                NextStart(partition) - partition.SizeBytes);
        if (start == partition.StartBytes) return start;

        partition.StartBytes = start;
        Changed?.Invoke();
        return start;
    }

    // Adds a partition into the free gap containing atBytes, at the start of that gap.
    // Without a size it takes the default size for its kind, or the whole gap if smaller.
    // Returns null when there is no free gap there, or the gap is too small.
    public Partition? Add(PartitionKind kind, string name, long atBytes, long? sizeBytes = null,
        bool isDefault = false, AmigaSettings? amiga = null)
    {
        if (FreeSegmentAt(atBytes) is not { } gap) return null;

        long size = Rules.AlignDown(Math.Min(sizeBytes ?? Rules.DefaultAddBytes(kind), gap.SizeBytes));
        if (size < Rules.MinimumBytes(kind)) return null;

        PartitionArea? children = kind == PartitionKind.AmigaHost
            ? new PartitionArea(size - Rules.RdbOverheadBytes, Rules)
            : null;
        if (kind == PartitionKind.Amiga) amiga ??= new AmigaSettings();

        var partition = new Partition(kind, name, gap.StartBytes, size, isDefault, children, amiga);
        _partitions.Add(partition);
        _partitions.Sort((a, b) => a.StartBytes.CompareTo(b.StartBytes));
        Changed?.Invoke();
        return partition;
    }

    // Removes a partition. Default partitions cannot be removed.
    public bool Remove(Partition partition)
    {
        CheckOwned(partition);
        if (partition.IsDefault) return false;
        _partitions.Remove(partition);
        Changed?.Invoke();
        return true;
    }

    // Moves every partition left so no free space is left between them.
    public void RemoveFreeSpace()
    {
        long at = 0;
        bool moved = false;
        foreach (var p in _partitions)
        {
            if (p.StartBytes != at) { p.StartBytes = at; moved = true; }
            at = p.EndBytes;
        }
        if (moved) Changed?.Invoke();
    }

    // Call after changing a partition's name or settings, so bars and tables redraw.
    public void NotifyChanged() => Changed?.Invoke();

    // For the inside of an Amiga host: follows the host's size. Never smaller than what is used.
    internal void SetSize(long sizeBytes)
    {
        long size = Math.Max(Rules.AlignDown(sizeBytes), UsedExtentBytes);
        if (size == SizeBytes) return;
        SizeBytes = size;
        Changed?.Invoke();
    }

    private long PreviousEnd(Partition partition)
    {
        int i = _partitions.IndexOf(partition);
        return i > 0 ? _partitions[i - 1].EndBytes : 0;
    }

    private long NextStart(Partition partition)
    {
        int i = _partitions.IndexOf(partition);
        return i < _partitions.Count - 1 ? _partitions[i + 1].StartBytes : SizeBytes;
    }

    private long AlignUp(long bytes) => (bytes + Rules.AlignBytes - 1) / Rules.AlignBytes * Rules.AlignBytes;

    private void CheckOwned(Partition partition)
    {
        if (!_partitions.Contains(partition))
            throw new ArgumentException("The partition is not in this area.", nameof(partition));
    }
}
