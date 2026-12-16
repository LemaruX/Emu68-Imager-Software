// A run of space holding partitions: either a whole disk, or the inside of one Amiga host
// partition. Keeps the partitions in order, never lets them overlap, and keeps every start
// and size a multiple of the alignment. The bars and tables in the app only call these
// methods, so the rules live in one place and are covered by tests.
//
// Positions are counted from the first usable byte: on the disk that is after the space the
// imager leaves at the start, inside an Amiga host it is after the RDB (as the current imager).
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

/// <summary>Where a new partition goes, as in the current imager's "Add partition" choices.</summary>
public enum AddPosition { AtEnd, LeftOfSelected, RightOfSelected }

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

    // End of the last partition.
    public long UsedExtentBytes => _partitions.Count == 0 ? 0 : _partitions[^1].EndBytes;

    public long UsedBytes => _partitions.Sum(p => p.SizeBytes);
    public long FreeBytes => SizeBytes - UsedBytes;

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

    /// <summary>Free space before the partition (back to the previous one or the start).</summary>
    public long FreeBefore(Partition partition) => partition.StartBytes - PreviousEnd(partition);

    /// <summary>Free space after the partition (up to the next one or the end).</summary>
    public long FreeAfter(Partition partition) => NextStart(partition) - partition.EndBytes;

    /// <summary>
    /// The free gap a new partition would go into: after the last partition, or just left or
    /// right of the selected one. Null when there is none.
    /// </summary>
    public Segment? GapFor(AddPosition position, Partition? selected)
    {
        (long start, long end) = position switch
        {
            AddPosition.AtEnd => (UsedExtentBytes, SizeBytes),
            AddPosition.LeftOfSelected when selected is not null && _partitions.Contains(selected)
                => (PreviousEnd(selected), selected.StartBytes),
            AddPosition.RightOfSelected when selected is not null && _partitions.Contains(selected)
                => (selected.EndBytes, NextStart(selected)),
            _ => (0L, 0L),
        };
        return end > start ? new Segment(start, end - start, null) : null;
    }

    // Smallest size the partition can have: the rule for its kind; for an Amiga host room for the
    // RDB and each Amiga partition in it at its smallest (they give up space when the host
    // shrinks); for an Amiga partition its imported files.
    // (v3: the current imager stops a host at the Amiga partitions' present sizes.)
    public long MinimumSizeOf(Partition partition)
    {
        long minimum = partition.MinimumBytes;
        if (partition.Children is { } children)
            minimum = Math.Max(minimum, children._partitions.Sum(children.MinimumSizeOf) + DiskSetup.RdbOverheadBytes);
        minimum = Math.Max(minimum, partition.ImportedFilesSpaceBytes);
        return Rules.AlignUp(minimum);
    }

    // Largest size the partition can grow to without moving: up to the next partition, or into
    // it when that partition may start later (it is pushed, down to its smallest size), or to
    // the end; and no more than its file system allows.
    // (v3: the current imager only grows a partition into free space.)
    public long MaximumSizeOf(Partition partition) =>
        Math.Min(GrowLimit(partition) - partition.StartBytes, Rules.AlignDown(partition.MaximumBytes));

    private long GrowLimit(Partition partition) =>
        Next(partition) is { CanResizeStart: true } next
            ? Math.Max(next.StartBytes, next.EndBytes - MinimumSizeOf(next))
            : NextStart(partition);

    // Changes the size, keeping the start. The size is clamped to what fits and rounded to
    // the alignment; a partition that grows into the next one makes it smaller from its start.
    // Returns the size actually set.
    public long Resize(Partition partition, long newSizeBytes)
    {
        CheckOwned(partition);
        long min = MinimumSizeOf(partition), max = MaximumSizeOf(partition);
        if (max < min) return partition.SizeBytes;
        long size = Math.Clamp(Rules.AlignDown(newSizeBytes), min, max);
        if (size == partition.SizeBytes) return size;

        long end = partition.StartBytes + size;
        if (Next(partition) is { } next && end > next.StartBytes)
        {
            next.SizeBytes = next.EndBytes - end;
            next.StartBytes = end;
            ResizeChildren(next);
        }
        partition.SizeBytes = size;
        ResizeChildren(partition);
        Changed?.Invoke();
        return size;
    }

    // Changes the size, keeping the end (dragging the left edge). Returns the size actually set.
    public long ResizeFromStart(Partition partition, long newSizeBytes)
    {
        CheckOwned(partition);
        if (!partition.CanResizeStart) return partition.SizeBytes;
        long most = Math.Min(partition.EndBytes - PreviousEnd(partition), Rules.AlignDown(partition.MaximumBytes));
        long min = MinimumSizeOf(partition);
        if (most < min) return partition.SizeBytes;
        long size = Math.Clamp(Rules.AlignDown(newSizeBytes), min, most);
        if (size == partition.SizeBytes) return size;

        partition.StartBytes = partition.EndBytes - size;
        partition.SizeBytes = size;
        ResizeChildren(partition);
        Changed?.Invoke();
        return size;
    }

    // Moves the partition within the free space either side of it, keeping its size.
    public long Move(Partition partition, long newStartBytes)
    {
        CheckOwned(partition);
        if (!partition.CanMove) return partition.StartBytes;
        long start = Math.Clamp(Rules.AlignDown(newStartBytes), PreviousEnd(partition),
                                NextStart(partition) - partition.SizeBytes);
        if (start == partition.StartBytes) return start;

        partition.StartBytes = start;
        Changed?.Invoke();
        return start;
    }

    // Removes a partition, if it may be deleted.
    public bool Remove(Partition partition)
    {
        CheckOwned(partition);
        if (!partition.CanDelete) return false;
        _partitions.Remove(partition);
        Changed?.Invoke();
        return true;
    }

    // Moves every partition that may move left, so no free space is left between them.
    /// <summary>True when some partition that may move has free space before it, so <see cref="RemoveFreeSpace"/> would change something.</summary>
    public bool HasFreeSpaceToMove
    {
        get
        {
            long at = 0;
            foreach (var p in _partitions)
            {
                if (p.StartBytes > at && p.CanMove) return true;
                at = p.EndBytes;
            }
            return false;
        }
    }

    public void RemoveFreeSpace()
    {
        long at = 0;
        bool moved = false;
        foreach (var p in _partitions)
        {
            if (p.StartBytes > at && p.CanMove) { p.StartBytes = at; moved = true; }
            at = p.EndBytes;
        }
        if (moved) Changed?.Invoke();
    }

    // Call after changing a partition's name or settings, so bars and tables redraw.
    public void NotifyChanged() => Changed?.Invoke();

    // Puts a partition made by DiskLayout into the area. It must fit in free space.
    internal void Insert(Partition partition)
    {
        if (partition.StartBytes < 0 || partition.EndBytes > SizeBytes ||
            _partitions.Any(p => p.StartBytes < partition.EndBytes && partition.StartBytes < p.EndBytes))
            throw new ArgumentException("The partition doesn't fit in free space.", nameof(partition));
        _partitions.Add(partition);
        _partitions.Sort((a, b) => a.StartBytes.CompareTo(b.StartBytes));
        Changed?.Invoke();
    }

    // Like Insert, for partitions read from a settings file: kept even if they overlap or
    // run past the end, so the file saves back as it was.
    internal void InsertAsLoaded(Partition partition)
    {
        _partitions.Add(partition);
        _partitions.Sort((a, b) => a.StartBytes.CompareTo(b.StartBytes));
    }

    // For the inside of an Amiga host, when the host changes size. As the current imager, the
    // Amiga partitions are packed to the start. Then (v3) if they no longer fit, the last one
    // gives up space first, then the one before it, each down to its smallest size; and if the
    // last one reached the end before, it grows to the new end.
    private void FitTo(long sizeBytes)
    {
        long size = Rules.AlignDown(sizeBytes);
        bool lastReachedEnd = _partitions.Count > 0 && _partitions[^1].EndBytes >= SizeBytes;

        long over = UsedBytes - size;
        for (int i = _partitions.Count - 1; i >= 0 && over > 0; i--)
        {
            var p = _partitions[i];
            long give = Math.Min(over, Math.Max(0, p.SizeBytes - MinimumSizeOf(p)));
            p.SizeBytes -= give;
            over -= give;
        }
        long at = 0;
        foreach (var p in _partitions)
        {
            p.StartBytes = at;
            at = p.EndBytes;
        }
        SizeBytes = Math.Max(size, UsedBytes);

        if (lastReachedEnd)
        {
            var last = _partitions[^1];
            long grow = Math.Min(SizeBytes - last.EndBytes, Rules.AlignDown(last.MaximumBytes) - last.SizeBytes);
            if (grow > 0) last.SizeBytes += grow;
        }
        Changed?.Invoke();
    }

    private static void ResizeChildren(Partition host) =>
        host.Children?.FitTo(DiskSetup.AmigaSpaceIn(host.SizeBytes));

    private Partition? Next(Partition partition)
    {
        int i = _partitions.IndexOf(partition);
        return i < _partitions.Count - 1 ? _partitions[i + 1] : null;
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

    private void CheckOwned(Partition partition)
    {
        if (!_partitions.Contains(partition))
            throw new ArgumentException("The partition is not in this area.", nameof(partition));
    }
}
