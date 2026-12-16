// The disk bar: draws the partitions and free space of one PartitionArea, side by side.
// Used for the whole disk and for the Amiga partitions inside an Amiga host.
//
//  - Click a partition or free space to select it (Selection is two-way, so the table follows).
//  - Drag either edge of a partition to resize it (the left edge only where the partition may
//    start elsewhere), or drag the middle to move it into free space either side.
//  - Small partitions are drawn at least MinSegmentWidth wide so they can still be seen and
//    clicked; free space only gets a sliver, so it doesn't push the scale out. The other
//    segments share the rest of the width by size.
//  - One pixel is a lot of bytes on a big disk (about 15 MiB on 16 GiB): hold Shift while
//    dragging for finer steps, or type the exact size in the table.
//
// All the size rules are in PartitionArea; this control only turns the mouse into calls to it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Emu68Imager.Core.Disk;

namespace Emu68Imager.App.Controls;

public class PartitionBar : Control
{
    private const double MinSegmentWidth = 64;  // narrowest a partition is drawn, in pixels
    private const double MinFreeWidth = 6;      // narrowest free space is drawn: a sliver, so the scale stays true
    private const double FineDrag = 16;         // holding Shift moves an edge this many times more slowly
    private const double GrabDistance = 6;      // how near an edge the mouse must be to resize
    private const double DragThreshold = 4;     // how far the mouse moves before a click becomes a move
    private const double Gap = 2;               // white line between segments

    public static readonly StyledProperty<PartitionArea?> AreaProperty =
        AvaloniaProperty.Register<PartitionBar, PartitionArea?>(nameof(Area));

    public static readonly StyledProperty<Segment?> SelectionProperty =
        AvaloniaProperty.Register<PartitionBar, Segment?>(nameof(Selection), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<bool> IsEditableProperty =
        AvaloniaProperty.Register<PartitionBar, bool>(nameof(IsEditable), true);

    public PartitionArea? Area
    {
        get => GetValue(AreaProperty);
        set => SetValue(AreaProperty, value);
    }

    public Segment? Selection
    {
        get => GetValue(SelectionProperty);
        set => SetValue(SelectionProperty, value);
    }

    // When false the bar only selects; sizes are changed in the table.
    public bool IsEditable
    {
        get => GetValue(IsEditableProperty);
        set => SetValue(IsEditableProperty, value);
    }

    static PartitionBar()
    {
        AffectsRender<PartitionBar>(SelectionProperty, IsEditableProperty);
        FocusableProperty.OverrideDefaultValue<PartitionBar>(true);
    }

    public PartitionBar()
    {
        Height = 72;
        Cursor = Cursor.Default;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AreaProperty)
        {
            if (change.OldValue is PartitionArea oldArea) oldArea.Changed -= OnAreaChanged;
            if (change.NewValue is PartitionArea newArea) newArea.Changed += OnAreaChanged;
            InvalidateVisual();
        }
    }

    private void OnAreaChanged() => InvalidateVisual();

    // ---- Layout: where each segment is drawn ----

    private readonly record struct Placed(Segment Segment, double X, double Width)
    {
        public double Right => X + Width;
    }

    private List<Placed> Layout(out double bytesPerPixel)
    {
        var placed = new List<Placed>();
        bytesPerPixel = 1;
        if (Area is not { SizeBytes: > 0 } area || Bounds.Width <= 0) return placed;

        var segments = area.Segments();
        double width = Bounds.Width;

        // Segments that would be drawn narrower than the minimum get the minimum; the rest
        // share what is left by size. Repeat, as shrinking the rest can push more below it.
        var small = new HashSet<int>();
        for (int pass = 0; pass < segments.Count; pass++)
        {
            double share = width - small.Sum(i => MinWidth(segments[i]));
            long rest = segments.Where((_, i) => !small.Contains(i)).Sum(s => s.SizeBytes);
            if (rest <= 0 || share <= 0) break;
            bool added = false;
            for (int i = 0; i < segments.Count; i++)
                if (!small.Contains(i) && segments[i].SizeBytes * share / rest < MinWidth(segments[i]))
                {
                    small.Add(i);
                    added = true;
                }
            if (!added) { bytesPerPixel = rest / share; break; }
        }

        double shareWidth = Math.Max(0, width - small.Sum(i => MinWidth(segments[i])));
        long shareBytes = Math.Max(1, segments.Where((_, i) => !small.Contains(i)).Sum(s => s.SizeBytes));
        if (small.Count == segments.Count) bytesPerPixel = area.SizeBytes / width;

        double x = 0;
        for (int i = 0; i < segments.Count; i++)
        {
            double w = small.Contains(i)
                ? Math.Min(MinWidth(segments[i]), width / segments.Count)
                : segments[i].SizeBytes * shareWidth / shareBytes;
            placed.Add(new Placed(segments[i], x, w));
            x += w;
        }
        return placed;
    }

    private static double MinWidth(Segment segment) => segment.IsFree ? MinFreeWidth : MinSegmentWidth;

    // ---- Drawing ----

    private static readonly IBrush FreeBrush = new SolidColorBrush(Color.Parse("#EEF0F3"));
    private static readonly IPen HatchPen = new Pen(new SolidColorBrush(Color.Parse("#DADDE3")), 1.5);
    private static readonly IPen SelectedPen = new Pen(new SolidColorBrush(Color.Parse("#1E2430")), 3);
    private static readonly IBrush DarkText = new SolidColorBrush(Color.Parse("#1E2430"));
    private static readonly IBrush MutedText = new SolidColorBrush(Color.Parse("#5F6673"));

    // Colour of a partition, by kind. Default partitions are darker, like the old legend.
    public static Color ColourOf(Partition partition) => (partition.Kind, partition.IsDefault) switch
    {
        (PartitionKind.Fat32, true) => Color.Parse("#E8A33D"),
        (PartitionKind.Fat32, false) => Color.Parse("#F3C677"),
        (PartitionKind.AmigaHost, true) => Color.Parse("#2F63DB"),
        (PartitionKind.AmigaHost, false) => Color.Parse("#7A9BEA"),
        (PartitionKind.Amiga, _) when partition.Amiga?.IsBootable == true => Color.Parse("#1F9D8F"),
        _ => Color.Parse("#5DBB8A"),
    };

    public override void Render(DrawingContext context)
    {
        var layout = Layout(out _);
        double h = Bounds.Height;

        using (context.PushClip(new RoundedRect(new Rect(Bounds.Size), 8)))
        {
            foreach (var p in layout)
            {
                var rect = new Rect(p.X, 0, Math.Max(0, p.Width - Gap), h);
                if (p.Segment.Partition is { } partition)
                {
                    var colour = ColourOf(partition);
                    context.FillRectangle(new SolidColorBrush(colour), rect);
                    var text = IsLight(colour) ? DarkText : Brushes.White;
                    DrawLabel(context, rect, partition.Name, ByteSize.Format(partition.SizeBytes), text);
                }
                else
                {
                    context.FillRectangle(FreeBrush, rect);
                    using (context.PushClip(rect))
                        for (double x = rect.X - h; x < rect.Right; x += 10)
                            context.DrawLine(HatchPen, new Point(x, h), new Point(x + h, 0));
                    DrawLabel(context, rect, "Free", ByteSize.Format(p.Segment.SizeBytes), MutedText);
                }

                if (IsSelected(p.Segment))
                    context.DrawRectangle(null, SelectedPen, rect.Deflate(1.5), 6, 6);
            }
        }
    }

    private static void DrawLabel(DrawingContext context, Rect rect, string name, string size, IBrush brush)
    {
        var nameText = MakeText(name, 13, FontWeight.SemiBold, brush);
        var sizeText = MakeText(size, 12, FontWeight.Normal, brush);
        double room = rect.Width - 10;

        if (nameText.Width <= room)
        {
            double top = (rect.Height - nameText.Height - sizeText.Height) / 2;
            context.DrawText(nameText, new Point(rect.X + (rect.Width - nameText.Width) / 2, top));
            if (sizeText.Width <= room)
                context.DrawText(sizeText, new Point(rect.X + (rect.Width - sizeText.Width) / 2, top + nameText.Height));
        }
        else if (sizeText.Width <= room)
        {
            context.DrawText(sizeText, new Point(rect.X + (rect.Width - sizeText.Width) / 2, (rect.Height - sizeText.Height) / 2));
        }
    }

    private static FormattedText MakeText(string text, double size, FontWeight weight, IBrush brush) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, weight), size, brush);

    private static bool IsLight(Color c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B > 170;

    private bool IsSelected(Segment segment) => Selection is { } s &&
        (segment.Partition is not null ? s.Partition == segment.Partition
                                       : s.IsFree && s.StartBytes == segment.StartBytes);

    // ---- Mouse ----

    private enum DragMode { None, Pending, Resize, ResizeStart, Move }

    private DragMode _drag;
    private Partition? _dragPartition;
    private double _dragStartX;
    private double _dragLastX;
    private double _dragValue;   // the size or start the mouse asks for, in bytes
    private double _bytesPerPixel;

    // The partition edge under x, if any: a right edge, or a left edge the partition may move.
    // Where two partitions touch, the left half of the grab area is the left one's right edge.
    private (Partition Partition, bool IsStart)? EdgeAt(List<Placed> layout, double x)
    {
        foreach (var p in layout)
        {
            if (p.Segment.Partition is not { } partition) continue;
            if (x <= p.Right && p.Right - x <= GrabDistance) return (partition, false);
            if (x >= p.X && x - p.X <= GrabDistance && partition.CanResizeStart) return (partition, true);
        }
        return null;
    }

    private Placed? SegmentAt(List<Placed> layout, double x) =>
        layout.Where(p => x >= p.X && x < p.Right).Select(p => (Placed?)p).FirstOrDefault()
        ?? (layout.Count > 0 && x >= layout[^1].Right ? layout[^1] : null);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Area is not { } area) return;
        Focus();

        var layout = Layout(out _bytesPerPixel);
        double x = e.GetPosition(this).X;
        bool left = e.GetCurrentPoint(this).Properties.IsLeftButtonPressed;

        if (left && IsEditable && EdgeAt(layout, x) is var (edge, isStart))
        {
            Selection = area.SegmentOf(edge);
            Begin(isStart ? DragMode.ResizeStart : DragMode.Resize, edge, x, edge.SizeBytes, e);
            return;
        }

        if (SegmentAt(layout, x) is not { } hit) return;
        Selection = hit.Segment;   // right-click selects too, so the context menu acts on it

        if (left && IsEditable && hit.Segment.Partition is { } partition)
            Begin(DragMode.Pending, partition, x, partition.StartBytes, e);
    }

    private void Begin(DragMode mode, Partition partition, double x, long value, PointerPressedEventArgs e)
    {
        _drag = mode;
        _dragPartition = partition;
        _dragStartX = x;
        _dragLastX = x;
        _dragValue = value;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        double x = e.GetPosition(this).X;

        if (_drag == DragMode.None)
        {
            bool overEdge = IsEditable && EdgeAt(Layout(out _), x) is not null;
            Cursor = new Cursor(overEdge ? StandardCursorType.SizeWestEast : StandardCursorType.Arrow);
            return;
        }

        if (Area is not { } area || _dragPartition is null) return;
        double dx = x - _dragStartX;

        if (_drag == DragMode.Pending)
        {
            if (Math.Abs(dx) < DragThreshold) return;
            _drag = DragMode.Move;
            Cursor = new Cursor(StandardCursorType.SizeAll);
        }

        // Each move adds to the asked-for value, so Shift can be pressed or let go mid-drag.
        double step = (x - _dragLastX) * _bytesPerPixel / (e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? FineDrag : 1);
        _dragLastX = x;
        _dragValue += _drag == DragMode.ResizeStart ? -step : step;
        long value = (long)Math.Max(0, _dragValue);
        switch (_drag)
        {
            case DragMode.Resize: area.Resize(_dragPartition, value); break;
            case DragMode.ResizeStart: area.ResizeFromStart(_dragPartition, value); break;
            default: area.Move(_dragPartition, value); break;
        }

        Selection = area.SegmentOf(_dragPartition);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_drag == DragMode.None) return;
        _drag = DragMode.None;
        _dragPartition = null;
        e.Pointer.Capture(null);
        Cursor = new Cursor(StandardCursorType.Arrow);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        InvalidateVisual();
    }
}
