// The disk bar: draws the partitions and lets you drag the right-hand edge of each one.
// Sizes are kept in MB, so the bar can be any width: it is simply redrawn when the window
// changes size.
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Emu68Trial;

public class PartitionBar : Control
{
    const long MinPartitionMB = 100;   // smallest size a partition can be dragged to
    const double GrabDistance = 6;     // how close (in pixels) the mouse must be to an edge

    public long DiskSizeMB { get; private set; }
    public long BootMB { get; private set; }
    public long AmigaMB { get; private set; }
    public long FreeMB => DiskSizeMB - BootMB - AmigaMB;

    public event Action? SizesChanged;

    enum Edge { None, BootEnd, AmigaEnd }
    Edge dragging = Edge.None;

    static readonly IBrush BootColour = new SolidColorBrush(Color.Parse("#FFE6A0"));
    static readonly IBrush AmigaColour = new SolidColorBrush(Color.Parse("#9EC3F0"));
    static readonly IBrush FreeColour = new SolidColorBrush(Color.Parse("#EEEEEE"));
    static readonly IPen Outline = new Pen(Brushes.Black, 1);

    public void SetDisk(long diskSizeMB, long bootMB, long amigaMB)
    {
        DiskSizeMB = diskSizeMB;
        BootMB = bootMB;
        AmigaMB = amigaMB;
        InvalidateVisual();
    }

    // Converts between MB and pixels across the width of the bar.
    double ToPixels(long mb) => Bounds.Width * mb / DiskSizeMB;
    long ToMB(double pixels) => (long)Math.Round(pixels / Bounds.Width * DiskSizeMB);

    public override void Render(DrawingContext context)
    {
        double h = Bounds.Height;
        double bootEnd = ToPixels(BootMB);
        double amigaEnd = ToPixels(BootMB + AmigaMB);

        DrawBlock(context, 0, bootEnd, h, BootColour, "Boot (FAT32)");
        DrawBlock(context, bootEnd, amigaEnd, h, AmigaColour, "Amiga (ID 76)");
        DrawBlock(context, amigaEnd, Bounds.Width, h, FreeColour, "Free space");
    }

    static void DrawBlock(DrawingContext context, double left, double right, double h, IBrush fill, string label)
    {
        var rect = new Rect(left, 0, Math.Max(0, right - left), h);
        context.DrawRectangle(fill, Outline, rect);

        var text = new FormattedText(label, System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, Typeface.Default, 12, Brushes.Black);
        if (text.Width + 8 < rect.Width)   // only draw the label if it fits
            context.DrawText(text, new Point(left + (rect.Width - text.Width) / 2, (h - text.Height) / 2));
    }

    Edge EdgeAt(double x)
    {
        if (Math.Abs(x - ToPixels(BootMB + AmigaMB)) <= GrabDistance) return Edge.AmigaEnd;
        if (Math.Abs(x - ToPixels(BootMB)) <= GrabDistance) return Edge.BootEnd;
        return Edge.None;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        dragging = EdgeAt(e.GetPosition(this).X);
        if (dragging != Edge.None) e.Pointer.Capture(this);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        dragging = Edge.None;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        double x = e.GetPosition(this).X;

        // Show a resize cursor when over an edge.
        Cursor = (dragging != Edge.None || EdgeAt(x) != Edge.None)
            ? new Cursor(StandardCursorType.SizeWestEast)
            : Cursor.Default;

        if (dragging == Edge.None) return;

        long mouseMB = ToMB(x);
        if (dragging == Edge.BootEnd)
        {
            // Boot partition grows or shrinks; the Amiga partition keeps its size and moves.
            long newBoot = Math.Clamp(mouseMB, MinPartitionMB, DiskSizeMB - AmigaMB);
            BootMB = newBoot;
        }
        else
        {
            // Amiga partition grows into, or gives back, free space.
            long newAmiga = Math.Clamp(mouseMB - BootMB, MinPartitionMB, DiskSizeMB - BootMB);
            AmigaMB = newAmiga;
        }

        InvalidateVisual();
        SizesChanged?.Invoke();
    }

    // Redraw when the window (and so the bar) changes size.
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        InvalidateVisual();
    }
}
