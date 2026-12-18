// Keeps a window on a small screen. The screen's usable size is the screen divided by its scaling
// (a 1920x1080 screen at 150% has 1280x720 to work with), less the title bar and borders. A window made
// for a bigger screen is made smaller, and moved up and left if its edge would be off the screen, so
// its buttons can always be reached. The pages inside scroll, so nothing is lost by a smaller window.
using System;
using Avalonia;
using Avalonia.Controls;

namespace Emu68Imager.App.Views;

public static class WindowFit
{
    /// <summary>Room for the title bar, the window's borders and the taskbar's gap, in device-independent pixels.</summary>
    public const double FrameAllowance = 48;

    /// <summary>The smallest a window may be made, however small the screen.</summary>
    public const double Smallest = 400;

    /// <summary>
    /// The size and smallest size to use for a window made for a bigger screen, on a screen with
    /// <paramref name="usableWidth"/> by <paramref name="usableHeight"/> to work with. Sizes already small enough are kept.
    /// </summary>
    public static (double Width, double Height, double MinWidth, double MinHeight) Limit(
        double width, double height, double minWidth, double minHeight, double usableWidth, double usableHeight)
    {
        double availWidth = Math.Max(Smallest, usableWidth - FrameAllowance / 2);
        double availHeight = Math.Max(Smallest, usableHeight - FrameAllowance);
        return (Math.Min(width, availWidth), Math.Min(height, availHeight),
            Math.Min(minWidth, availWidth), Math.Min(minHeight, availHeight));
    }

    /// <summary>Fits <paramref name="window"/> to the screen it opens on, when it opens.</summary>
    public static void Apply(Window window)
    {
        window.Opened += (_, _) =>
        {
            var screen = window.Screens.ScreenFromWindow(window) ?? window.Screens.Primary;
            if (screen is null || screen.Scaling <= 0)
                return;
            var area = screen.WorkingArea;
            double usableWidth = area.Width / screen.Scaling, usableHeight = area.Height / screen.Scaling;

            // The window sizes itself to its contents when it has no height of its own.
            bool selfSized = double.IsNaN(window.Height);
            var (w, h, minW, minH) = Limit(double.IsNaN(window.Width) ? window.Bounds.Width : window.Width,
                selfSized ? window.Bounds.Height : window.Height, window.MinWidth, window.MinHeight, usableWidth, usableHeight);
            // A window that sizes itself to its contents is given a limit, so the contents scroll rather than
            // run off the screen. Other windows are only made smaller to start with; their minimum is set in
            // their XAML, low enough for any screen, as changing it once the window is open isn't reliable.
            if (selfSized)
                window.MaxHeight = Math.Max(Smallest, usableHeight - FrameAllowance);
            if (!double.IsNaN(window.Width) && w < window.Width)
                window.Width = w;
            if (!selfSized && h < window.Height)
                window.Height = h;

            // Back onto the screen if a corner is off it.
            var frame = window.FrameSize ?? new Size(window.Bounds.Width, window.Bounds.Height);
            int pixelWidth = (int)(frame.Width * screen.Scaling), pixelHeight = (int)(Math.Min(frame.Height, usableHeight) * screen.Scaling);
            int x = Math.Clamp(window.Position.X, area.X, Math.Max(area.X, area.Right - pixelWidth));
            int y = Math.Clamp(window.Position.Y, area.Y, Math.Max(area.Y, area.Bottom - pixelHeight));
            if (x != window.Position.X || y != window.Position.Y)
                window.Position = new PixelPoint(x, y);
        };
    }
}
